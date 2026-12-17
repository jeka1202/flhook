using System;
using FLHook.NET;
class StorageTest {
    static void Check(bool ok){ if(!ok) throw new Exception("Storage assertion failed"); }
    static void Main(){
        var store=new WarehouseStore();
        string owner=Guid.NewGuid().ToString("N");
        Check(Warehouse.Compartment(owner,0)==owner);
        try{Warehouse.Compartment(owner,12);throw new Exception("Invalid bin");}catch(ArgumentOutOfRangeException){}
        string account=new string('A',64);
        Check(Warehouse.EditBin(account,-1,"Water")==4);
        Check(Warehouse.EditBin(account,4,"Ice 1")==4);
        Check(Warehouse.BinNames(account)[4]=="Ice 1"&&Warehouse.BinNames(new string('B',64)).Length==4);
        try{Warehouse.EditBin(account,0,"Bad");throw new Exception("Root rename");}catch(ArgumentException){}
        for(int i=0;i<12;i++){
            string key=Warehouse.Compartment(owner,i);
            Check(store.Quantity(key,1,2)==0);
            var x=new WarehouseTransfer{Owner=key,Character="Test",BaseName="Base",Nickname="water",BaseId=1,SystemId=3,ArchetypeId=2,Count=5+i,Before=5+i,After=0,Deposit=true};
            string tx=store.Prepare(x);
            Check(store.HasPending(key));
            store.Complete(key,tx);
            Check(!store.HasPending(key));
            x.Deposit=false;x.Before=0;x.Count=x.After=2;
            store.Complete(key,store.Prepare(x));
            x.Count=x.After=20;
            try{store.Prepare(x);throw new Exception("Overdraw");}catch(InvalidOperationException){}
        }
        for(int i=0;i<12;i++)Check(store.Quantity(Warehouse.Compartment(owner,i),1,2)==3+i);
        string source=Warehouse.Compartment(owner,4);
        var sale=new WarehouseSale{Owner=source,Character="Test",BaseName="Base",Nickname="water",BaseId=1,SystemId=3,ArchetypeId=2,Count=2,BeforeCash=0,AfterCash=10};
        string ticket=store.PrepareSale(sale);
        Check(store.HasPending(source));
        store.CompleteSale(source,ticket);
        Check(store.Quantity(source,1,2)==5&&store.Quantity(owner,1,2)==3&&!store.HasPending(source));
        var buy=new WarehousePurchase{Owner=source,Character="Test",BaseName="Base",Nickname="water",BaseId=1,SystemId=3,ArchetypeId=2,Count=6,BeforeCash=60,AfterCash=0};
        string purchase=store.PreparePurchase(buy);
        try{store.CompletePurchase(owner,purchase);throw new Exception("Wrong destination accepted");}catch(InvalidOperationException){}
        store.CompletePurchase(source,purchase);
        Check(store.Quantity(source,1,2)==11&&store.Quantity(owner,1,2)==3&&!store.HasPending(source));
        Console.WriteLine("PASS container purchase and wrong destination rejection");
        Console.WriteLine("PASS storage isolation and transfers");
    }
}
