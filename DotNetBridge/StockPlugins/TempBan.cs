// C# port of TempBan by w0dk4. Original: Plugins/Public/tempban/Main.cpp.
using FLHook.NET;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
public sealed class TempBan : Plugin {
    private sealed class Ban {public string Name;public DateTime Expires;}
    private readonly Dictionary<string,Ban> bans=new Dictionary<string,Ban>(StringComparer.OrdinalIgnoreCase);
    private string Store {get{return Path.Combine(DataDirectory,"tempbans.tsv");}}
    private static string Encode(string s){return Convert.ToBase64String(Encoding.UTF8.GetBytes(s));}
    private static string Decode(string s){return Encoding.UTF8.GetString(Convert.FromBase64String(s));}
    public override void OnLoad(){
        if(File.Exists(Store))foreach(string line in File.ReadAllLines(Store)){
            string[] p=line.Split('\t');long ticks;
            if(p.Length!=3||!Int64.TryParse(p[2],out ticks)||ticks<=DateTime.UtcNow.Ticks||ticks>DateTime.MaxValue.Ticks)continue;
            string id=Decode(p[0]);if(id.Length==0)throw new InvalidDataException("Empty account ID");
            bans[id]=new Ban{Name=Decode(p[1]),Expires=new DateTime(ticks,DateTimeKind.Utc)};
        }
        Log("Loaded "+bans.Count+" active temporary bans");
    }
    private void Persist(){
        var lines=new List<string>();
        foreach(var p in bans)if(p.Value.Expires>DateTime.UtcNow)
            lines.Add(Encode(p.Key)+"\t"+Encode(p.Value.Name)+"\t"+p.Value.Expires.Ticks.ToString(CultureInfo.InvariantCulture));
        string temp=Store+".new";File.WriteAllLines(temp,lines.ToArray(),new UTF8Encoding(false));
        if(File.Exists(Store))File.Replace(temp,Store,null);else File.Move(temp,Store);
    }
    [Every(1000)]public void Expire(){
        var expired=new List<string>();
        foreach(var p in bans)if(p.Value.Expires<=DateTime.UtcNow)expired.Add(p.Key);
        foreach(string id in expired)bans.Remove(id);
        if(expired.Count>0)Persist();
    }
    public override bool OnAccountLogin(uint client,string account){
        Ban ban;return bans.TryGetValue(account,out ban)&&ban.Expires>DateTime.UtcNow;
    }
    public override string OnAdminCommand(string command,string name,string value){
        if(command=="tempbans"){
            Expire();var lines=new List<string>();
            foreach(var p in bans)lines.Add(p.Value.Name+" until "+p.Value.Expires.ToString("u",CultureInfo.InvariantCulture));
            return lines.Count==0?"No active temporary bans":String.Join(Environment.NewLine,lines.ToArray());
        }
        bool extend=command=="tempbanextend";if(extend)command="tempban";
        if(command!="tempban"&&command!="tempunban")return null;
        if(String.IsNullOrWhiteSpace(name))return "Usage: "+command+" <character>"+(command=="tempban"?" <minutes>":"");
        int minutes=0;
        if(command=="tempban"&&(!Int32.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out minutes)||minutes<1||minutes>525600))
            return "ERR duration must be 1-525600 minutes";
        string id=Accounts.Id(name);Ban previous;bool existed=bans.TryGetValue(id,out previous);
        if(extend&&existed&&previous.Expires>=DateTime.UtcNow.AddMinutes(minutes))return "OK";
        if(command=="tempunban")bans.Remove(id);
        else bans[id]=new Ban{Name=name,Expires=DateTime.UtcNow.AddMinutes(minutes)};
        try{Persist();}catch{if(existed)bans[id]=previous;else bans.Remove(id);throw;}
        Log(command+" applied to character "+name);
        // As in original, a new ban denies the next login; does not kick an existing session.
        return "OK";
    }
}
