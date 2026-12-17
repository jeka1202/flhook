using System;
using FLHook.NET;
class StorageTest {
    static void Check(bool ok){ if(!ok) throw new Exception("Storage assertion failed"); }
    static void Main(){
        var store=new WarehouseStore();
        string owner=Guid.NewGuid().ToString("N");
        Check(Warehouse.Compartment(owner,0)==owner);
        try{Warehouse.Compartment(owner,4);throw new Exception("Invalid bin");}catch(ArgumentOutOfRangeException){}
        for(int i=0;i<4;i++){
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
        for(int i=0;i<4;i++)Check(store.Quantity(Warehouse.Compartment(owner,i),1,2)==3+i);
        Console.WriteLine("PASS storage isolation and transfers");
    }
}
