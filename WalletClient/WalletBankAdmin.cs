using System;
using System.IO;
using System.Diagnostics;

internal static class WalletBankAdmin {
    private static string PathToLedger(){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        if(!File.Exists(Path.Combine(root,"FLHook.NET.SDK.dll")))throw new IOException("Run this executable from the server FLHook.NET directory.");
        return Path.Combine(root,"Data","WalletBank","WalletBank",WalletBankLedger.FileName);
    }
    private static void RequireStopped(){
        var processes=Process.GetProcessesByName("FLServer");
        try{if(processes.Length!=0)throw new InvalidOperationException("Stop all FLServer processes first.");}
        finally{foreach(var p in processes)p.Dispose();}
    }
    public static int Main(string[] args){
        try{
            RequireStopped();
            string path=PathToLedger();
            if(args.Length==1&&args[0]=="init"){
                WalletBankLedger.Initialize(path);
                Console.WriteLine("New empty bank journal initialized: "+path);
                return 0;
            }
            if(args.Length==1&&args[0]=="pending"){
                using(var l=new WalletBankLedger(path)){
                    var rows=l.PendingAll();
                    Console.WriteLine("Pending transfers: "+rows.Length);
                    foreach(var t in rows)Console.WriteLine(t.Id+" | "+t.Name+" | "+(t.Deposit?"deposit":"withdraw")+" "+t.Amount+
                        " | native "+t.NativeBefore+" -> "+t.NativeAfter+" | bank "+t.BankBefore+" -> "+t.BankAfter);
                }
                return 0;
            }
            if(args.Length==4&&args[0]=="resolve"&&(args[2]=="commit"||args[2]=="abort")){
                string reason=args[3].Trim();
                if(reason.Length<8||reason.Length>480)throw new ArgumentException("Provide an evidence-based reason (8-480 characters).");
                using(var l=new WalletBankLedger(path)){
                    WalletBankLedger.Transfer found=null;
                    foreach(var t in l.PendingAll())if(t.Id==args[1])found=t;
                    if(found==null)throw new InvalidOperationException("No such pending transfer.");
                    Console.WriteLine(found.Name+" | native "+found.NativeBefore+" -> "+found.NativeAfter+" | bank "+found.BankBefore+" -> "+found.BankAfter);
                    Console.WriteLine("WARNING: this tool does NOT change native cash. Resolve only after independent verification.");
                    Console.WriteLine("Type the exact transaction ID to confirm "+args[2]+":");
                    if(Console.ReadLine()!=found.Id){Console.WriteLine("Cancelled.");return 2;}
                    l.Finish(found.Id,args[2]=="commit","offline review: "+reason);
                    Console.WriteLine("Resolution recorded.");
                }
                return 0;
            }
            Console.WriteLine("WalletBankAdmin.exe init | pending | resolve TXID commit|abort \"verified evidence\"");
            return 2;
        }catch(Exception e){Console.Error.WriteLine("ERROR: "+e.Message);return 1;}
    }
}
