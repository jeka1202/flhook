// Original MarketFucker by Alley. Candidate port of the watched-market rules.
// Ship changes are audit-only until the full ship-purchase packet sequence is verified.
using System;
using System.Collections.Generic;
using System.IO;
using FLHook.NET;
public sealed class MarketFucker : Plugin {
    private readonly Dictionary<uint,HashSet<uint>> ships=new Dictionary<uint,HashSet<uint>>();
    private readonly HashSet<uint> bases=new HashSet<uint>();
    private readonly Dictionary<uint,string> watched=new Dictionary<uint,string>();
    private readonly Dictionary<uint,Dictionary<uint,int>> sales=new Dictionary<uint,Dictionary<uint,int>>();
    private bool enabled,ready,initialized;
    public override void OnLoad(){enabled=StockPorts.Enabled("MarketFucker");Log(enabled?"Market policy enabled (ship checks audit-only)":"Market policy disabled");}
    private void Initialize(){
        if(initialized||!enabled)return;initialized=true;
        try{
            foreach(var s in IndustryData.Sections(IndustryData.DataPath(@"equipment\market_ships.ini"))){
                if(!StockPorts.Section(s[0],"BaseGood"))continue;
                string name=StockPorts.Value(s,"base");if(name.Length==0)continue;
                uint b=StockPorts.Hash(name);HashSet<uint> list;
                if(!ships.TryGetValue(b,out list))ships[b]=list=new HashSet<uint>();
                foreach(var e in s)if(StockPorts.Key(e,"marketgood"))list.Add(StockPorts.Hash(IndustryData.Csv(e.Value)[0]));
            }
            foreach(var s in IndustryData.Sections(IndustryData.DataPath(@"equipment\market_commodities.ini"))){
                if(!StockPorts.Section(s[0],"BaseGood"))continue;
                string n=StockPorts.Value(s,"base");if(n.Length>0&&!n.Equals("iw09_03_base",StringComparison.OrdinalIgnoreCase))bases.Add(StockPorts.Hash(n));
            }
            foreach(var e in GameFiles.ReadIni(StockPorts.Config("alley_mf.cfg")))
                if(StockPorts.Section(e,"items")&&StockPorts.Key(e,"item")){
                    string n=IndustryData.Clean(e.Value);if(n.Length>0)watched[StockPorts.Hash(n)]=n;
                }
            StockGoods.Load();ready=true;
            Log("Loaded "+ships.Count+" ship markets, "+bases.Count+" commodity bases, "+watched.Count+" watched goods");
        }catch(Exception e){Log("Market configuration unavailable: "+e.Message);}
    }
    private void Audit(Player p,uint b,uint good,string action){
        string name;watched.TryGetValue(good,out name);
        string line=DateTime.UtcNow.ToString("O")+" "+StockPorts.SafeLine(p.Name)+" "+b+" "+(name??good.ToString())+" "+action;
        Log(line);try{File.AppendAllText(Path.Combine(DataDirectory,"market_audit.log"),line+Environment.NewLine);}catch(IOException){}
    }
    private int Sales(uint client,uint good){Dictionary<uint,int> d;int n;return sales.TryGetValue(client,out d)&&d.TryGetValue(good,out n)?n:0;}
    private void Change(uint client,uint good,int n){
        Dictionary<uint,int> d;if(!sales.TryGetValue(client,out d))sales[client]=d=new Dictionary<uint,int>();
        int count=Math.Max(0,Math.Min(100000,Sales(client,good)+n));
        if(count==0)d.Remove(good);else d[good]=count;
    }
    public override bool DenyPurchase(Player p,uint baseId,uint goodId,int count){
        if(!enabled)return false;Initialize();if(!ready||p.Location.BaseId!=baseId)return false;
        var good=StockGoods.Find(goodId);if(good==null)return false;
        if(good.Category=="ship"){
            HashSet<uint> allowed;
            if(!ships.TryGetValue(baseId,out allowed)||!allowed.Contains(goodId))Audit(p,baseId,goodId,"unlisted ship package (audit only)");
            return false;
        }
        if(good.Category!="equipment"||!bases.Contains(baseId)||!watched.ContainsKey(goodId))return false;
        if(Sales(p.Id,goodId)>0)return false;
        Audit(p,baseId,goodId,"unlisted watched equipment purchase denied");
        p.SendMessage("ERR This item is not available for purchase at this base.");return true;
    }
    public override void OnEvent(GameEvent e){
        if(!enabled)return;
        if(e.Type==EventType.Tick){Initialize();return;}
        if(!ready||e.ClientId==0)return;
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterSelect||e.Type==EventType.BaseEnter||e.Type==EventType.PlayerLaunch){sales.Remove(e.ClientId);return;}
        if(e.Type!=EventType.GoodBuy&&e.Type!=EventType.GoodSell)return;
        Player p=e.Player;uint b=p.Location.BaseId;var good=StockGoods.Find(e.A);
        if(good==null||good.Category!="equipment"||!watched.ContainsKey(e.A)||!bases.Contains(b)||e.SignedB<=0)return;
        if(e.Type==EventType.GoodSell){Change(p.Id,e.A,1);Audit(p,b,e.A,"sale callback");}
        else if(Sales(p.Id,e.A)>0){Change(p.Id,e.A,-1);Audit(p,b,e.A,"buyback callback");}
    }
}
