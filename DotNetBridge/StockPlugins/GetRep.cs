// C# port of Getrep by Laz, with help from Alex.
using FLHook.NET;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
public sealed class GetRep : Plugin {
    private sealed class Faction {public string Nick;public uint Ids;}
    private readonly List<Faction> factions=new List<Faction>();
    public override void OnLoad(){
        var groups=new Dictionary<int,Faction>();
        foreach(var e in GameFiles.ReadIni(Path.Combine(GameFiles.ExeDirectory,"..","DATA","initialworld.ini"))){
            if(!e.Section.Equals("Group",StringComparison.OrdinalIgnoreCase))continue;
            Faction f;if(!groups.TryGetValue(e.SectionIndex,out f)){f=new Faction();groups.Add(e.SectionIndex,f);}
            string v=e.Value.Split(';')[0].Trim();
            if(e.Key.Equals("nickname",StringComparison.OrdinalIgnoreCase))f.Nick=v;
            if(e.Key.Equals("ids_name",StringComparison.OrdinalIgnoreCase))UInt32.TryParse(v,out f.Ids);
        }
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in groups.Values)if(!String.IsNullOrWhiteSpace(f.Nick)&&names.Add(f.Nick))factions.Add(f);
        factions.Sort((a,b)=>StringComparer.OrdinalIgnoreCase.Compare(a.Nick,b.Nick));
        Log("Loaded "+factions.Count+" factions");
    }
    [Command("rep"),Command("rep*")]
    public void Reputation(Player p){
        if(factions.Count==0){p.Reply("ERR No factions found in DATA/initialworld.ini");return;}
        var results=new List<KeyValuePair<string,float>>();
        foreach(var f in factions){
            try{
                float value=p.GetReputation(f.Nick);
                string name=f.Ids==0?"":GameFiles.ResourceString(f.Ids);
                results.Add(new KeyValuePair<string,float>(String.IsNullOrEmpty(name)?f.Nick:name,value));
            }catch(GameApiException e){p.Reply("ERR "+f.Nick+": "+e.Code);return;}
        }
        results.Sort((a,b)=>{int cmp=a.Value.CompareTo(b.Value);return cmp!=0?cmp:StringComparer.OrdinalIgnoreCase.Compare(a.Key,b.Key);});
        foreach(var row in results)p.Reply("Faction: "+row.Key+" - "+row.Value.ToString("0.00",CultureInfo.InvariantCulture));
    }
}
