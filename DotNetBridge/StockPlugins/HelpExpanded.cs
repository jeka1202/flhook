// C# port of Expanded Help Menu by Laz, with help from Alex.
// This pinned FLHook does not export HkChangeIDSString. Preserve content via chat.
using FLHook.NET;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
public sealed class HelpExpanded : Plugin {
    private sealed class Menu {public string Title,Xml;}
    private readonly SortedDictionary<string,Menu> menus=new SortedDictionary<string,Menu>(StringComparer.OrdinalIgnoreCase);
    private bool enabled=true;
    public override void OnLoad(){
        foreach(var e in GameFiles.ReadIni(GameFiles.PluginConfig("laz_help.cfg"))){
            if(e.Section.Equals("Config",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("Enabled",StringComparison.OrdinalIgnoreCase)){
                string v=e.Value.Trim().ToLowerInvariant();enabled=v!="no"&&v!="false"&&v!="0";
            }
            if(!e.Section.Equals("Commands",StringComparison.OrdinalIgnoreCase)||!e.Key.Equals("help",StringComparison.OrdinalIgnoreCase))continue;
            string[] a=e.Value.Split(new[]{','},3);
            if(a.Length!=3||String.IsNullOrWhiteSpace(a[0]))continue;
            menus[a[0].Trim()]=new Menu{Title=a[1].Trim(),Xml=a[2].Trim()};
        }
        Log("Loaded "+menus.Count+" help menus");
    }
    private bool Valid(Player p){
        if(!enabled){p.Reply("The extended help menu is currently disabled.");return false;}
        if(p.InCharacterMenu||(p.Location.BaseId==0&&p.ShipId==0)){p.Reply("ERR: You must be alive to use this command.");return false;}
        return true;
    }
    private static string Plain(string xml){
        var settings=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,ConformanceLevel=ConformanceLevel.Fragment,MaxCharactersInDocument=262144};
        var text=new StringBuilder();
        using(var reader=XmlReader.Create(new StringReader(xml),settings)){
            while(reader.Read()){
                if(reader.NodeType==XmlNodeType.Text||reader.NodeType==XmlNodeType.CDATA)text.Append(reader.Value);
                else if(reader.NodeType==XmlNodeType.Element&&(reader.Name.Equals("PARA",StringComparison.OrdinalIgnoreCase)||reader.Name.Equals("BR",StringComparison.OrdinalIgnoreCase)))text.AppendLine();
            }
        }
        return text.ToString();
    }
    private static void Display(Player p,string title,string text){
        p.Reply(title);
        foreach(string paragraph in text.Replace("\r","").Split('\n')){
            string remaining=paragraph.Trim();
            while(remaining.Length>0){
                int length=Math.Min(remaining.Length,180);
                if(length<remaining.Length){int space=remaining.LastIndexOf(' ',length-1,length);if(space>0)length=space;}
                if(length>0&&Char.IsHighSurrogate(remaining[length-1]))length--;
                if(length==0)length=Math.Min(2,remaining.Length);
                p.Reply(remaining.Substring(0,length));
                remaining=remaining.Substring(length).TrimStart();
            }
        }
        p.Reply("OK");
    }
    [Command("helpmenu"),Command("helpmenu*")]
    public void Help(Player p,string args){
        if(!Valid(p))return;
        string name=args.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries).Length==0?"":args.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries)[0];
        if(name==""){
            p.Reply("Available help commands: /rules, /start");
            foreach(string key in menus.Keys)p.Reply("/helpmenu "+key);
            return;
        }
        Menu m;if(!menus.TryGetValue(name,out m)){p.Reply("ERR Unknown help menu: "+name);return;}
        try{Display(p,m.Title,Plain(m.Xml));}catch(XmlException){p.Reply("ERR Invalid help XML in laz_help.cfg");}
    }
    private void Special(Player p,string key,string title,uint id){
        if(!Valid(p))return;
        Menu m;if(menus.TryGetValue(key,out m)){Display(p,m.Title,Plain(m.Xml));return;}
        string infocard=GameFiles.Infocard(id);
        if(String.IsNullOrEmpty(infocard)){p.Reply("ERR Infocard "+id+" unavailable; configure "+key+" in laz_help.cfg");return;}
        try{Display(p,title,Plain(infocard));}catch(XmlException){p.Reply("ERR Unsupported infocard format");}
    }
    [Command("rules"),Command("rules*")] public void Rules(Player p){Special(p,"rules","Discovery RP 24/7 Server Rules",501446);}
    [Command("start"),Command("start*")] public void Start(Player p){Special(p,"start","Getting Started",500709);}
}
