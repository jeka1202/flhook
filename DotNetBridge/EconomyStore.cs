// Warehouse.NET economy foundation. C# 5 / .NET Framework 4.8, x86.
// All SQL values are bound, not interpolated. Never expose this API to a client.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace FLHook.NET {
    internal sealed class EconomyDb : IDisposable {
        private const string Dll="warehouse_sqlite3.dll";
        private const CallingConvention CC=CallingConvention.Cdecl;
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]private static extern IntPtr LoadLibraryExW(string path,IntPtr file,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern IntPtr GetModuleHandleW(string name);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern uint GetModuleFileNameW(IntPtr module,StringBuilder path,uint capacity);
        [DllImport(Dll,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern int sqlite3_open16(string file,out IntPtr db);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern int sqlite3_close_v2(IntPtr db);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern int sqlite3_busy_timeout(IntPtr db,int ms);
        [DllImport(Dll,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int bytes,out IntPtr statement,IntPtr tail);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern int sqlite3_bind_parameter_count(IntPtr stmt);
        [DllImport(Dll,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)]private static extern int sqlite3_bind_text16(IntPtr stmt,int index,string value,int bytes,IntPtr destroy);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern int sqlite3_bind_int64(IntPtr stmt,int index,long value);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern IntPtr sqlite3_column_text16(IntPtr stmt,int column);
        [DllImport(Dll,CallingConvention=CC,ExactSpelling=true)]private static extern int sqlite3_finalize(IntPtr stmt);
        private IntPtr db;
        private static void Load(){
            string path=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Dll));
            if(!File.Exists(path))throw new FileNotFoundException("Bundled SQLite x86 library missing",path);
            IntPtr h=GetModuleHandleW(Dll);
            if(h==IntPtr.Zero)h=LoadLibraryExW(path,IntPtr.Zero,8);
            if(h==IntPtr.Zero)throw new IOException("SQLite load failed: "+Marshal.GetLastWin32Error());
            var actual=new StringBuilder(32768);
            if(GetModuleFileNameW(h,actual,(uint)actual.Capacity)==0||!Path.GetFullPath(actual.ToString()).Equals(path,StringComparison.OrdinalIgnoreCase))
                throw new IOException("Unexpected SQLite module path");
        }
        internal EconomyDb(string file){
            Load();
            int code=sqlite3_open16(file,out db);
            try{
                Check(code);Check(sqlite3_busy_timeout(db,150));
                Run("PRAGMA synchronous=FULL");
                Run("PRAGMA foreign_keys=ON");
                Run("PRAGMA trusted_schema=OFF");
            }catch{Dispose();throw;}
        }
        private void Check(int code){if(code!=0)throw new IOException("SQLite "+code+": "+(db==IntPtr.Zero?"open failed":Marshal.PtrToStringUni(sqlite3_errmsg16(db))));}
        internal List<string[]> Run(string sql,params object[] args){
            IntPtr stmt=IntPtr.Zero;
            try{
                Check(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero));
                if(stmt==IntPtr.Zero||sqlite3_bind_parameter_count(stmt)!=args.Length)throw new InvalidOperationException("SQL argument count");
                for(int i=0;i<args.Length;i++){
                    string text=args[i] as string;
                    if(text!=null){
                        if(text.IndexOf('\0')>=0)throw new ArgumentException("NUL in SQL argument");
                        Check(sqlite3_bind_text16(stmt,i+1,text,-1,new IntPtr(-1)));
                    }else Check(sqlite3_bind_int64(stmt,i+1,Convert.ToInt64(args[i],CultureInfo.InvariantCulture)));
                }
                var rows=new List<string[]>();
                for(;;){
                    int code=sqlite3_step(stmt);if(code==101)break;
                    if(code!=100)Check(code);
                    int n=sqlite3_column_count(stmt);var row=new string[n];
                    for(int i=0;i<n;i++){IntPtr p=sqlite3_column_text16(stmt,i);row[i]=p==IntPtr.Zero?"":Marshal.PtrToStringUni(p);}
                    rows.Add(row);if(rows.Count>10000)throw new IOException("Query row limit");
                }return rows;
            }finally{if(stmt!=IntPtr.Zero)sqlite3_finalize(stmt);}
        }
        internal T Transaction<T>(Func<T> action){
            Run("BEGIN IMMEDIATE");
            try{T value=action();Run("COMMIT");return value;}
            catch{try{Run("ROLLBACK");}catch{}throw;}
        }
        public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close_v2(db);db=IntPtr.Zero;}}
    }
    public sealed class WarehouseLine {
        public uint BaseId, SystemId, ArchetypeId;
        public string BaseName, Nickname;
        public long Quantity;
        public int Category;
    }
    public sealed class WarehouseTransfer {
        public string Id,Owner,Character,BaseName,Nickname,Created;
        public uint BaseId,SystemId,ArchetypeId;
        public int Count,Before,After;
        public bool Deposit;
        public int Category;
    }
    public sealed class WarehousePurchase {
        public string Id,Owner,Character,BaseName,Nickname,Created;
        public uint BaseId,SystemId,ArchetypeId;
        public int Count,Category,BeforeCash,AfterCash;
    }
    public sealed class WarehouseSale {
        public string Owner,Character,BaseName,Nickname;
        public uint BaseId,SystemId,ArchetypeId;
        public int Count,Category,BeforeCash,AfterCash;
    }
    // Stock belongs to the server account, not the reusable client ID or character name.
    // Every unresolved engine transfer holds an account-wide lock in the persistent database.
    public sealed class WarehouseStore {
        private readonly string file;
        public const long MaxQuantity=1000000000000L;
        public const int MaxTransfer=100000;
        public WarehouseStore(){
            string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data","Economy");
            Directory.CreateDirectory(folder);file=Path.Combine(folder,"economy.sqlite3");
            using(var db=new EconomyDb(file)){
                var mode=db.Run("PRAGMA journal_mode=DELETE");
                if(mode.Count!=1||!mode[0][0].Equals("delete",StringComparison.OrdinalIgnoreCase))throw new IOException("Database journal mode unavailable");
                db.Transaction<int>(()=>{
                    db.Run("CREATE TABLE IF NOT EXISTS economy_schema (component TEXT PRIMARY KEY, version INTEGER NOT NULL)");
                    db.Run("INSERT OR IGNORE INTO economy_schema VALUES ('warehouse',1)");
                    var version=db.Run("SELECT version FROM economy_schema WHERE component='warehouse'");
                    if(version.Count!=1||version[0][0]!="1")throw new InvalidDataException("Unsupported warehouse schema");
                    db.Run("CREATE TABLE IF NOT EXISTS warehouse_stock (owner TEXT NOT NULL, base_id INTEGER NOT NULL, system_id INTEGER NOT NULL, arch_id INTEGER NOT NULL, base_name TEXT NOT NULL, nickname TEXT NOT NULL, quantity INTEGER NOT NULL CHECK(typeof(quantity)='integer' AND quantity BETWEEN 0 AND 1000000000000), PRIMARY KEY(owner,base_id,arch_id))");
                    db.Run("CREATE TABLE IF NOT EXISTS warehouse_transfer (id TEXT PRIMARY KEY, owner TEXT NOT NULL, character TEXT NOT NULL, base_id INTEGER NOT NULL, system_id INTEGER NOT NULL, arch_id INTEGER NOT NULL, base_name TEXT NOT NULL, nickname TEXT NOT NULL, quantity INTEGER NOT NULL CHECK(quantity BETWEEN 1 AND 100000), direction INTEGER NOT NULL CHECK(direction IN (0,1)), before_count INTEGER NOT NULL, after_count INTEGER NOT NULL, created TEXT NOT NULL, state TEXT NOT NULL CHECK(state IN ('prepared','committed','cancelled')), finished TEXT)");
                    db.Run("CREATE UNIQUE INDEX IF NOT EXISTS warehouse_one_pending ON warehouse_transfer(owner) WHERE state='prepared'");
                    db.Run("CREATE INDEX IF NOT EXISTS warehouse_history ON warehouse_transfer(owner,created)");
                    // Additive migration: v0.2 warehouses contained commodities only.
                    if(!db.Run("PRAGMA table_info(warehouse_stock)").Exists(r=>r[1]=="category"))
                        db.Run("ALTER TABLE warehouse_stock ADD COLUMN category INTEGER NOT NULL DEFAULT 0 CHECK(category BETWEEN 0 AND 4)");
                    if(!db.Run("PRAGMA table_info(warehouse_transfer)").Exists(r=>r[1]=="category"))
                        db.Run("ALTER TABLE warehouse_transfer ADD COLUMN category INTEGER NOT NULL DEFAULT 0 CHECK(category BETWEEN 0 AND 4)");
                    db.Run("CREATE TABLE IF NOT EXISTS warehouse_purchase(id TEXT PRIMARY KEY,owner TEXT NOT NULL,character TEXT NOT NULL,base_id INTEGER NOT NULL,system_id INTEGER NOT NULL,arch_id INTEGER NOT NULL,base_name TEXT NOT NULL,nickname TEXT NOT NULL,quantity INTEGER NOT NULL CHECK(quantity BETWEEN 1 AND 100000),category INTEGER NOT NULL CHECK(category BETWEEN 0 AND 4),before_cash INTEGER NOT NULL,after_cash INTEGER NOT NULL CHECK(after_cash>=0 AND after_cash<before_cash),created TEXT NOT NULL,state TEXT NOT NULL CHECK(state IN ('prepared','committed')),finished TEXT)");
                    db.Run("CREATE UNIQUE INDEX IF NOT EXISTS warehouse_one_pending_purchase ON warehouse_purchase(owner) WHERE state='prepared'");
                    db.Run("CREATE TABLE IF NOT EXISTS warehouse_sale(id TEXT PRIMARY KEY,owner TEXT NOT NULL,character TEXT NOT NULL,base_id INTEGER NOT NULL,system_id INTEGER NOT NULL,arch_id INTEGER NOT NULL,base_name TEXT NOT NULL,nickname TEXT NOT NULL,quantity INTEGER NOT NULL CHECK(quantity BETWEEN 1 AND 100000),category INTEGER NOT NULL CHECK(category BETWEEN 0 AND 4),before_cash INTEGER NOT NULL CHECK(before_cash>=0),after_cash INTEGER NOT NULL CHECK(after_cash>before_cash AND after_cash<=2147483647),created TEXT NOT NULL,state TEXT NOT NULL CHECK(state IN ('prepared','committed')),finished TEXT)");
                    db.Run("CREATE UNIQUE INDEX IF NOT EXISTS warehouse_one_pending_sale ON warehouse_sale(owner) WHERE state='prepared'");
                    db.Run("CREATE INDEX IF NOT EXISTS warehouse_category ON warehouse_stock(owner,base_id,category,nickname)");
                    return 0;
                });
            }
        }
        public static string OwnerKey(Player p){
            if(p.InCharacterMenu)throw new InvalidOperationException("Select a character first");
            string id=Accounts.Id(p.Name);
            if(String.IsNullOrWhiteSpace(id))throw new InvalidOperationException("Account identity unavailable");
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("account:"+id))).Replace("-","");
        }
        private static long Long(string s){return Int64.Parse(s,CultureInfo.InvariantCulture);}
        private static uint UInt(string s){return UInt32.Parse(s,CultureInfo.InvariantCulture);}
        private static long Balance(EconomyDb db,string owner,uint b,uint arch){
            var rows=db.Run("SELECT quantity FROM warehouse_stock WHERE owner=? AND base_id=? AND arch_id=?",owner,b,arch);
            return rows.Count==0?0:Long(rows[0][0]);
        }
        public long Quantity(string owner,uint b,uint arch){using(var db=new EconomyDb(file))return Balance(db,owner,b,arch);}
        public WarehouseLine[] List(string owner,uint b,int page,int category=-1,int pageSize=20){
            if(page<1||page>100000||category< -1||category>4||pageSize<1||pageSize>20)throw new ArgumentOutOfRangeException("page");
            using(var db=new EconomyDb(file)){
                var rows=db.Run("SELECT base_id,system_id,arch_id,base_name,nickname,quantity,category FROM warehouse_stock WHERE owner=? AND quantity>0 AND (?=0 OR base_id=?) AND (?<0 OR category=?) ORDER BY base_name,base_id,nickname,arch_id LIMIT ? OFFSET ?",owner,b,b,category,category,pageSize,(page-1)*pageSize);
                var list=new List<WarehouseLine>();
                foreach(var r in rows)list.Add(new WarehouseLine{BaseId=UInt(r[0]),SystemId=UInt(r[1]),ArchetypeId=UInt(r[2]),BaseName=r[3],Nickname=r[4],Quantity=Long(r[5]),Category=(int)Long(r[6])});
                return list.ToArray();
            }
        }
        private static WarehouseTransfer FromRow(string[] r){
            return new WarehouseTransfer{Id=r[0],Owner=r[1],Character=r[2],BaseId=UInt(r[3]),SystemId=UInt(r[4]),ArchetypeId=UInt(r[5]),BaseName=r[6],Nickname=r[7],Count=(int)Long(r[8]),Deposit=r[9]=="1",Before=(int)Long(r[10]),After=(int)Long(r[11]),Created=r[12],Category=(int)Long(r[13])};
        }
        private const string Fields="id,owner,character,base_id,system_id,arch_id,base_name,nickname,quantity,direction,before_count,after_count,created,category";
        public WarehouseTransfer[] Pending(string owner){
            using(var db=new EconomyDb(file)){
                var rows=db.Run("SELECT "+Fields+" FROM warehouse_transfer WHERE state='prepared' AND (?='' OR owner=?) ORDER BY created LIMIT 100",owner,owner);
                return rows.ConvertAll(FromRow).ToArray();
            }
        }
        public string Prepare(WarehouseTransfer x){
            if(x==null||String.IsNullOrEmpty(x.Owner)||String.IsNullOrEmpty(x.Character)||x.BaseId==0||x.ArchetypeId==0||
               x.Count<1||x.Count>MaxTransfer||x.Category<0||x.Category>4||x.Before<0||x.After<0||
               x.After!=(long)x.Before+(x.Deposit?-x.Count:x.Count))throw new ArgumentException("Invalid transfer");
            using(var db=new EconomyDb(file))return db.Transaction<string>(()=>{
                if(Locked(db,x.Owner))
                    throw new InvalidOperationException("Unresolved warehouse transaction; contact administrator");
                CheckCategory(db,x.Owner,x.BaseId,x.ArchetypeId,x.Category);
                long quantity=Balance(db,x.Owner,x.BaseId,x.ArchetypeId);
                if(x.Deposit&&quantity>MaxQuantity-x.Count)throw new InvalidOperationException("Warehouse quantity limit");
                if(!x.Deposit&&quantity<x.Count)throw new InvalidOperationException("Not enough stock at this base");
                string id=Guid.NewGuid().ToString("N"),utc=DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture);
                db.Run("INSERT INTO warehouse_transfer("+Fields+",state) VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,'prepared')",id,x.Owner,x.Character,x.BaseId,x.SystemId,x.ArchetypeId,x.BaseName,x.Nickname,x.Count,x.Deposit?1:0,x.Before,x.After,utc,x.Category);
                if(!x.Deposit)db.Run("UPDATE warehouse_stock SET quantity=quantity-? WHERE owner=? AND base_id=? AND arch_id=?",x.Count,x.Owner,x.BaseId,x.ArchetypeId);
                return id;
            });
        }
        public void Complete(string owner,string id){
            using(var db=new EconomyDb(file))db.Transaction<int>(()=>{
                var rows=db.Run("SELECT "+Fields+" FROM warehouse_transfer WHERE id=? AND owner=? AND state='prepared'",id,owner);
                if(rows.Count!=1)throw new InvalidOperationException("No pending transfer");
                var x=FromRow(rows[0]);
                if(x.Deposit){
                    if(Balance(db,x.Owner,x.BaseId,x.ArchetypeId)>MaxQuantity-x.Count)throw new InvalidOperationException("Warehouse quantity limit");
                    db.Run("INSERT OR IGNORE INTO warehouse_stock(owner,base_id,system_id,arch_id,base_name,nickname,quantity,category) VALUES(?,?,?,?,?,?,0,?)",x.Owner,x.BaseId,x.SystemId,x.ArchetypeId,x.BaseName,x.Nickname,x.Category);
                    db.Run("UPDATE warehouse_stock SET quantity=quantity+? WHERE owner=? AND base_id=? AND arch_id=?",x.Count,x.Owner,x.BaseId,x.ArchetypeId);
                }
                db.Run("UPDATE warehouse_transfer SET state='committed',finished=? WHERE id=? AND state='prepared'",DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture),id);
                return 0;
            });
        }

        private static bool Locked(EconomyDb db,string owner){
            return db.Run("SELECT id FROM warehouse_transfer WHERE owner=? AND state='prepared' UNION ALL SELECT id FROM warehouse_purchase WHERE owner=? AND state='prepared' UNION ALL SELECT id FROM warehouse_sale WHERE owner=? AND state='prepared' LIMIT 1",owner,owner,owner).Count!=0;
        }
        public bool HasPending(string owner){using(var db=new EconomyDb(file))return Locked(db,owner);}
        public string[] PendingPurchases(string owner){
            using(var db=new EconomyDb(file)){
                return db.Run("SELECT id,character,base_name,nickname,quantity,before_cash,after_cash,created FROM warehouse_purchase WHERE state='prepared' AND (?='' OR owner=?) ORDER BY created LIMIT 100",owner,owner).ConvertAll(r=>String.Join(" | ",r)).ToArray();
            }
        }
        // Reserve stock durably BEFORE crediting the game character. A crash leaves
        // a prepared sale and account-wide lock; never replay an uncertain payment.
        public string PrepareSale(WarehouseSale x){
            if(x==null||String.IsNullOrEmpty(x.Owner)||String.IsNullOrEmpty(x.Character)||x.BaseId==0||x.ArchetypeId==0||
               x.Count<1||x.Count>MaxTransfer||x.Category<0||x.Category>4||x.BeforeCash<0||x.AfterCash<=x.BeforeCash)
                throw new ArgumentException("Invalid warehouse sale");
            using(var db=new EconomyDb(file))return db.Transaction<string>(()=>{
                if(Locked(db,x.Owner))throw new InvalidOperationException("Unresolved warehouse operation");
                CheckCategory(db,x.Owner,x.BaseId,x.ArchetypeId,x.Category);
                if(Balance(db,x.Owner,x.BaseId,x.ArchetypeId)<x.Count)throw new InvalidOperationException("Not enough warehouse stock");
                string id=Guid.NewGuid().ToString("N");
                db.Run("INSERT INTO warehouse_sale(id,owner,character,base_id,system_id,arch_id,base_name,nickname,quantity,category,before_cash,after_cash,created,state) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,'prepared')",
                    id,x.Owner,x.Character,x.BaseId,x.SystemId,x.ArchetypeId,x.BaseName,x.Nickname,x.Count,x.Category,x.BeforeCash,x.AfterCash,DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture));
                db.Run("UPDATE warehouse_stock SET quantity=quantity-? WHERE owner=? AND base_id=? AND arch_id=?",x.Count,x.Owner,x.BaseId,x.ArchetypeId);
                return id;
            });
        }
        public void CompleteSale(string owner,string id){
            using(var db=new EconomyDb(file))db.Transaction<int>(()=>{
                if(db.Run("SELECT id FROM warehouse_sale WHERE id=? AND owner=? AND state='prepared'",id,owner).Count!=1)
                    throw new InvalidOperationException("No prepared sale");
                db.Run("UPDATE warehouse_sale SET state='committed',finished=? WHERE id=? AND owner=? AND state='prepared'",DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture),id,owner);
                return 0;
            });
        }
        public string[] PendingSales(string owner){
            using(var db=new EconomyDb(file))return db.Run("SELECT id,character,base_name,nickname,quantity,before_cash,after_cash,created FROM warehouse_sale WHERE state='prepared' AND (?='' OR owner=?) ORDER BY created LIMIT 100",owner,owner).ConvertAll(r=>String.Join(" | ",r)).ToArray();
        }
        private static void CheckCategory(EconomyDb db,string owner,uint b,uint arch,int category){
            var rows=db.Run("SELECT category FROM warehouse_stock WHERE owner=? AND base_id=? AND arch_id=?",owner,b,arch);
            if(rows.Count!=0&&Long(rows[0][0])!=category)throw new InvalidOperationException("Item category changed; administrator review required");
        }
        public string PreparePurchase(WarehousePurchase x){
            if(x==null||String.IsNullOrEmpty(x.Owner)||String.IsNullOrEmpty(x.Character)||x.BaseId==0||x.ArchetypeId==0||x.Count<1||x.Count>MaxTransfer||x.Category<0||x.Category>4||x.AfterCash<0||x.BeforeCash<=x.AfterCash)
                throw new ArgumentException("Invalid warehouse purchase");
            using(var db=new EconomyDb(file))return db.Transaction<string>(()=>{
                if(Locked(db,x.Owner))throw new InvalidOperationException("Unresolved warehouse operation");
                CheckCategory(db,x.Owner,x.BaseId,x.ArchetypeId,x.Category);
                if(Balance(db,x.Owner,x.BaseId,x.ArchetypeId)>MaxQuantity-x.Count)throw new InvalidOperationException("Warehouse quantity limit");
                string id=Guid.NewGuid().ToString("N");
                db.Run("INSERT INTO warehouse_purchase(id,owner,character,base_id,system_id,arch_id,base_name,nickname,quantity,category,before_cash,after_cash,created,state) VALUES(?,?,?,?,?,?,?,?,?,?,?,?,?,'prepared')",id,x.Owner,x.Character,x.BaseId,x.SystemId,x.ArchetypeId,x.BaseName,x.Nickname,x.Count,x.Category,x.BeforeCash,x.AfterCash,DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture));
                return id;
            });
        }
        public void CompletePurchase(string owner,string id){
            using(var db=new EconomyDb(file))db.Transaction<int>(()=>{
                var rows=db.Run("SELECT base_id,system_id,arch_id,base_name,nickname,quantity,category FROM warehouse_purchase WHERE id=? AND owner=? AND state='prepared'",id,owner);
                if(rows.Count!=1)throw new InvalidOperationException("No prepared purchase");
                var x=rows[0];uint b=UInt(x[0]),sys=UInt(x[1]),arch=UInt(x[2]);long n=Long(x[5]);int category=(int)Long(x[6]);
                CheckCategory(db,owner,b,arch,category);
                if(Balance(db,owner,b,arch)>MaxQuantity-n)throw new InvalidOperationException("Warehouse quantity limit");
                db.Run("INSERT OR IGNORE INTO warehouse_stock(owner,base_id,system_id,arch_id,base_name,nickname,quantity,category) VALUES(?,?,?,?,?,?,0,?)",owner,b,sys,arch,x[3],x[4],category);
                db.Run("UPDATE warehouse_stock SET quantity=quantity+? WHERE owner=? AND base_id=? AND arch_id=?",n,owner,b,arch);
                db.Run("UPDATE warehouse_purchase SET state='committed',finished=? WHERE id=? AND state='prepared'",DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture),id);
                return 0;
            });
        }
    }
}
