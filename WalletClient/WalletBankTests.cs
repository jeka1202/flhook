using System;
using System.IO;
using System.Text;

internal static class WalletBankTests {
    private static void Check(bool ok,string what){if(!ok)throw new Exception(what);}
    private static string Id(){return Guid.NewGuid().ToString("N");}
    private static void Reject(Action work,string message){
        bool rejected=false;
        try{work();}catch(InvalidOperationException){rejected=true;}catch(InvalidDataException){rejected=true;}catch(IOException){rejected=true;}catch(ArgumentException){rejected=true;}
        Check(rejected,message);
    }
    public static int Main(){
        Check(WalletBankLedger.CanCredit((ulong)Int64.MaxValue-1,1)&&!WalletBankLedger.CanCredit((ulong)Int64.MaxValue,1),"signed bank cap");
        int n;ulong b;
        Check(WalletBankLedger.Plan(true,Int32.MaxValue,UInt64.MaxValue-(ulong)Int32.MaxValue,Int32.MaxValue,out n,out b)&&n==0&&b==UInt64.MaxValue,"deposit UInt64 max");
        Check(!WalletBankLedger.Plan(true,1,UInt64.MaxValue,1,out n,out b),"bank overflow");
        Check(!WalletBankLedger.Plan(true,0,0,1,out n,out b),"insufficient game funds");
        Check(!WalletBankLedger.Plan(true,-1,0,1,out n,out b),"negative native");
        Check(!WalletBankLedger.Plan(false,0,10,11,out n,out b),"insufficient bank");
        Check(!WalletBankLedger.Plan(false,Int32.MaxValue,100,1,out n,out b),"stock headroom");
        Check(!WalletBankLedger.Plan(false,0,UInt64.MaxValue,2147483648UL,out n,out b),"signed boundary");
        Check(!WalletBankLedger.Plan(true,100,0,0,out n,out b),"zero");
        Check(WalletBankLedger.Plan(false,0,UInt64.MaxValue,Int32.MaxValue,out n,out b)&&n==Int32.MaxValue&&b==UInt64.MaxValue-(ulong)Int32.MaxValue,"max withdrawal");
        string root=Path.Combine(Path.GetTempPath(),"walletbank-"+Id());Directory.CreateDirectory(root);
        try{
            string path=Path.Combine(root,"test.journal"),a=WalletBankLedger.Hash("pilot A"),c=WalletBankLedger.Hash("pilot B");
            string first=Id(),withdraw=Id(),aborted=Id();
            Reject(()=>{using(var l=new WalletBankLedger(path)){}}, "missing ledger auto-created");
            WalletBankLedger.Initialize(path);
            Reject(()=>WalletBankLedger.Initialize(path),"overwrite allowed");
            using(var l=new WalletBankLedger(path)){
                var tx=l.Prepare(first,a,"Pilot A",true,100,0,50);
                Check(tx.NativeAfter==50&&tx.BankAfter==50&&l.Balance(a)==0&&l.Pending(a)!=null,"prepare must not credit bank");
                Reject(()=>l.Prepare(Id(),a,"Pilot A",true,100,0,1),"parallel operation");
                l.Finish(first,true,"verified");
                Check(l.Balance(a)==50&&l.Balance(c)==0&&l.Pending(a)==null,"commit and isolation");
                Reject(()=>l.Finish(first,true,"replay"),"duplicate commit");
                Reject(()=>l.Prepare(first,a,"Pilot A",true,100,50,1),"duplicate ticket");
                // Three additional max deposits (independent legitimate game receipts).
                for(int i=0;i<3;i++){
                    string id=Id();l.Prepare(id,a,"Pilot A",true,Int32.MaxValue,l.Balance(a),Int32.MaxValue);l.Finish(id,true,"verified");
                }
                Check(l.Balance(a)==6442450991UL,"balance > UInt32");
                l.Prepare(withdraw,a,"Pilot A",false,0,l.Balance(a),1000);
            }
            using(var l=new WalletBankLedger(path)){
                Check(l.Recent(a).Length==4&&l.Recent(c).Length==0,"replay excludes pending and isolates history");
                Check(l.Balance(a)==6442450991UL&&l.Pending(a).Id==withdraw,"durable pending withdrawal");
                Reject(()=>l.Prepare(Id(),a,"Pilot A",false,0,l.Balance(a),1),"pending lock after restart");
                l.Finish(withdraw,true,"offline evidence");
                Check(l.Balance(a)==6442449991UL,"withdraw commit");
                l.Prepare(aborted,c,"Pilot B",true,123,0,123);
                l.Finish(aborted,false,"verified no native change");
                Check(l.Balance(c)==0&&l.Pending(c)==null,"abort");
            }
            using(var l=new WalletBankLedger(path))Check(l.Balance(a)==6442449991UL&&l.Balance(c)==0,"replay");
            // Four peer routes; extended-to-extended exceeds 2^32.
            string peer=Id();
            using(var l=new WalletBankLedger(path)){
                var x=l.PreparePeer(peer,a,c,"Pilot A","Pilot B",true,true,0,0,4294967297UL);
                Check(x.NewB==4294967297UL&&l.Locked(a)&&l.Locked(c),"dual prepare");
                Reject(()=>l.Prepare(Id(),c,"Pilot B",true,100,0,1),"peer lock blocks own operations");
                l.FinishPeer(peer,true,"verified");
                Check(l.Recent(c).Length==1&&l.Recent(c)[0].Contains("Pilot A")&&l.Recent(a)[0].Contains("Pilot B"),"peer history");
                Check(l.Balance(c)==4294967297UL,"full UInt64 peer credit");
                Reject(()=>l.PreparePeer(peer,a,c,"Pilot A","Pilot B",true,true,0,0,1),"peer replay");
                var y=l.PreparePeer(Id(),a,c,"Pilot A","Pilot B",false,true,10,0,10);
                Check(y.AfterA==0&&y.NewB==4294967307UL,"local to extended");
                l.FinishPeer(y.Id,true,"verified");
                y=l.PreparePeer(Id(),c,a,"Pilot B","Pilot A",true,false,0,0,5);
                Check(y.AfterB==5&&y.NewA==4294967302UL,"extended to local");
                l.FinishPeer(y.Id,true,"verified");
                Reject(()=>l.PreparePeer(Id(),a,c,"Pilot A","Pilot B",false,false,5,Int32.MaxValue,1),"destination overflow");
                y=l.PreparePeer(Id(),a,c,"Pilot A","Pilot B",false,false,5,2,3);
                Check(y.AfterA==2&&y.AfterB==5,"local to local");
            }
            using(var l=new WalletBankLedger(path)){
                Check(l.PeerPending().Length==1&&l.Locked(a)&&l.Locked(c),"dual lock survives restart");
                l.FinishPeer(l.PeerPending()[0].Id,false,"verified neither native cash changed");
                Check(!l.Locked(a)&&!l.Locked(c),"dual abort unlocks");
            }
            string fresh=Path.Combine(root,"fresh.journal");
            WalletBankLedger.EnsureInitialized(fresh,true);
            WalletBankLedger.EnsureInitialized(fresh,true);
            File.Delete(fresh);
            Reject(()=>WalletBankLedger.EnsureInitialized(fresh,true),"missing initialized journal recreated");
            WalletBankLedger.EnsureInitialized(path,true);
            string partial=Path.Combine(root,"partial.journal");File.Copy(path,partial);File.AppendAllText(partial,"incomplete");
            Reject(()=>{using(var l=new WalletBankLedger(partial)){}}, "torn tail accepted");
            string corrupt=Path.Combine(root,"corrupt.journal");
            File.WriteAllText(corrupt,File.ReadAllText(path).Replace("|6442449991|","|6442449992|"));
            Reject(()=>{using(var l=new WalletBankLedger(corrupt)){}}, "corrupt checksum accepted");
            string save=Path.Combine(root,"pilot.fl");
            byte[] raw=Encoding.ASCII.GetBytes("[Player]\r\nname = CI Pilot\r\nmoney = 12345\r\nship_archetype = 999\r\n");
            File.WriteAllBytes(save,raw);Check(WalletBank.ReadSavedCash(save)==12345,"plain save");
            byte[] encoded=new byte[raw.Length+4];Array.Copy(Encoding.ASCII.GetBytes("FLS1"),encoded,4);
            for(int i=0;i<raw.Length;i++)encoded[i+4]=(byte)(raw[i]^((("Gene"[i%4]+i)&255)|128));
            File.WriteAllBytes(save,encoded);Check(WalletBank.ReadSavedCash(save)==12345,"FLS1 save");
            File.WriteAllText(save,"[Player]\r\nname=x\r\nship_archetype=999\r\nmoney=1\r\nmoney=2\r\n");
            Reject(()=>WalletBank.ReadSavedCash(save),"ambiguous cash accepted");
            Console.WriteLine("PASS: exact UInt64 bounds, multi-billion savings, replay protection, durable pending, manual resolution, save validation and corruption detection.");
            return 0;
        }finally{Directory.Delete(root,true);}
    }
}

