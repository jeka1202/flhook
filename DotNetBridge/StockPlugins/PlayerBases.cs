// PlayerBases: original recipe catalog, state model and factory tick algorithm.
// Native base spawn, market synchronization, bank and docking remain untouched.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using FLHook.NET;
public sealed class PlayerBases : Plugin {
    public sealed class Recipe {
        public string Nickname,Product,Name;
        public int Rate,Level;
        public readonly SortedDictionary<string,long> Materials=new SortedDictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    }
    // Pure managed factory core, no engine or external file changes.
    public sealed class Factory {
        public readonly Queue<Recipe> Queue=new Queue<Recipe>();
        public Recipe Active {get;private set;}
        public readonly SortedDictionary<string,long> Remaining=new SortedDictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        public bool Tick(IDictionary<string,long> inventory,Func<string,bool> canAdd){
            if(Active==null&&Queue.Count>0){
                Active=Queue.Dequeue();Remaining.Clear();
                foreach(var x in Active.Materials)Remaining.Add(x.Key,x.Value);
            }
            if(Active==null)return false;
            bool cooked=true;
            foreach(var key in new List<string>(Remaining.Keys)){
                long n=Math.Min(Remaining[key],Active.Rate);
                if(n==0)continue;cooked=false;
                long have;
                if(inventory.TryGetValue(key,out have)&&have>=n){
                    inventory[key]=have-n;Remaining[key]-=n;return false;
                }
            }
            if(!cooked||!canAdd(Active.Product))return false;
            long prior;inventory.TryGetValue(Active.Product,out prior);
            inventory[Active.Product]=checked(prior+1);
            Active=null;Remaining.Clear();return true;
        }
    }
    private readonly Dictionary<string,Recipe> recipes=new Dictionary<string,Recipe>(StringComparer.OrdinalIgnoreCase);
    private bool enabled,ready;
    private int tickTime=20;
    public override void OnLoad(){
        enabled=StockPorts.Enabled("PlayerBases");if(!enabled)return;
        try{
            foreach(var e in GameFiles.ReadIni(StockPorts.Config("base.cfg")))
                if(StockPorts.Section(e,"general")&&StockPorts.Key(e,"tick_time"))tickTime=IndustryData.Int(IndustryData.Clean(e.Value),1,3600);
            foreach(string file in new[]{"base_recipe_items.cfg","base_recipe_modules.cfg"}){
                foreach(var s in IndustryData.Sections(StockPorts.Config(file))){
                    if(!StockPorts.Section(s[0],"recipe"))continue;
                    var r=new Recipe{Nickname=StockPorts.Value(s,"nickname"),Product=StockPorts.Value(s,"produced_item"),
                        Name=StockPorts.Value(s,"infotext"),Rate=IndustryData.Int(StockPorts.Value(s,"cooking_rate","1"),1,100000000),
                        Level=IndustryData.Int(StockPorts.Value(s,"reqlevel","0"),0,10000)};
                    if(r.Nickname.Length==0||r.Product.Length==0)throw new FormatException("Incomplete recipe");
                    foreach(var e in s)if(StockPorts.Key(e,"consumed")){
                        var a=IndustryData.Csv(e.Value);if(a.Length!=2)throw new FormatException("Invalid consumed entry");
                        r.Materials[a[0]]=IndustryData.Int(a[1],1,Int32.MaxValue);
                    }
                    recipes.Add(r.Nickname,r);
                }
            }
            ready=true;Log("PlayerBases "+recipes.Count+" recipes; tick="+tickTime+" seconds. Factory core available; engine integration pending.");
        }catch(Exception e){Log("Base recipe config: "+e.Message);}
    }
    public override string OnAdminCommand(string cmd,string a,string b){
        if(!enabled||!ready)return null;
        if(cmd=="csrecipes"){
            var t=new StringBuilder("Recipes: "+recipes.Count+", tick "+tickTime+" s").AppendLine();
            foreach(var r in recipes.Values)t.AppendLine(r.Nickname+" -> "+r.Product+" (level "+r.Level+")");
            return t.ToString();
        }
        if(cmd=="csrecipe"){
            Recipe r;if(!recipes.TryGetValue(a,out r))return "ERR Unknown recipe";
            var t=new StringBuilder(r.Name+" -> "+r.Product).AppendLine();long ticks=1;
            foreach(var p in r.Materials){t.AppendLine(p.Key+" = "+p.Value);ticks=checked(ticks+(p.Value+r.Rate-1)/r.Rate);}
            return t.Append("Minimum factory time with all materials: "+(ticks*tickTime)+" seconds").ToString();
        }return null;
    }
}
