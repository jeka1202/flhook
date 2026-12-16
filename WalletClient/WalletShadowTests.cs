using System;
using System.IO;

public static class WalletShadowTests {
    private static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
    private static void Eq(WalletShadowLedger l,string key,int native,ulong balance,bool frozen=false){
        var s=l.Get(key);
        Check(s!=null&&s.Native==native&&s.Balance==balance&&s.Frozen==frozen,"unexpected state");
    }
    public static int Main(){
        ulong result;
        Check(WalletShadowLedger.TryDelta(0,0,out result)&&result==0,"zero");
        Check(WalletShadowLedger.TryDelta(UInt64.MaxValue-1,1,out result)&&result==UInt64.MaxValue,"maximum");
        Check(!WalletShadowLedger.TryDelta(UInt64.MaxValue,1,out result),"overflow");
        Check(!WalletShadowLedger.TryDelta(0,-1,out result),"underflow");
        Check(WalletShadowLedger.TryDelta(UInt64.MaxValue,Int64.MinValue,out result)&&result==UInt64.MaxValue-(1UL<<63),"signed minimum");
        string root=Path.Combine(Path.GetTempPath(),"walletshadow-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{
            string path=Path.Combine(root,"test.journal");
            string a=WalletShadowLedger.Hash("pilot A"),b=WalletShadowLedger.Hash("pilot B"),c=WalletShadowLedger.Hash("pilot C");
            using(var l=new WalletShadowLedger(path)){
                Check(l.Observe(a,100,5000000000UL,true)=="init","seed");
                Eq(l,a,100,5000000100UL);
                Check(l.Observe(a,137,0,false)=="live","credit");
                Check(l.Observe(a,137,0,false)=="unchanged","duplicate");
                Check(l.Observe(a,101,0,false)=="live","debit");
                Eq(l,a,101,5000000101UL);
                Check(l.Observe(b,0,UInt64.MaxValue,true)=="init","max seed");
                Check(l.Observe(b,1,0,false)=="quarantine","overflow quarantine");
                Eq(l,b,0,UInt64.MaxValue,true);
                Check(l.Observe(c,-1,0,true)=="invalid_opening","negative opening");
                Check(l.Observe(c,2,0,true)=="init","pilot separation");
                Check(l.Observe(c,-2147483648,0,false)=="quarantine","native negative");
                Eq(l,c,2,2,true);
            }
            using(var l=new WalletShadowLedger(path)){
                Eq(l,a,101,5000000101UL);Eq(l,b,0,UInt64.MaxValue,true);
                Check(l.Observe(a,301,0,true)=="gap","reconnect observation");
                Eq(l,a,301,5000000301UL);
                Check(l.Observe(b,0,0,false)=="frozen","persisted quarantine");
                Eq(l,c,2,2,true);
            }
            string incomplete=Path.Combine(root,"partial.journal");
            File.Copy(path,incomplete);File.AppendAllText(incomplete,"partial");
            bool rejected=false;
            try{using(var l=new WalletShadowLedger(incomplete)){}}
            catch(InvalidDataException){rejected=true;}
            Check(rejected,"incomplete tail accepted");
            string corrupt=Path.Combine(root,"corrupt.journal");
            string data=File.ReadAllText(path);
            File.WriteAllText(corrupt,data.Replace("|5000000301|","|5000000302|"));
            rejected=false;
            try{using(var l=new WalletShadowLedger(corrupt)){}}
            catch(InvalidDataException){rejected=true;}
            Check(rejected,"bad record accepted");
            Console.WriteLine("PASS: UInt64 bounds, signed delta, shadow net accounting, identity separation, durable restart, freeze and tamper/tail detection");
            return 0;
        }finally{Directory.Delete(root,true);}
    }
}
