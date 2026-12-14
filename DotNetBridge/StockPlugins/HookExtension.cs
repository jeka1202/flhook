// Managed HookExt lifecycle, no machine-code patching or writes to .fl.
using System;
using FLHook.NET;
public sealed class HookExtension : Plugin {
    private bool initialized,enabled;
    private void Import(Player p){
        try{if(!p.InCharacterMenu)HookExt.ImportCharacter(p.Name);}
        catch(Exception e){Log("HookExt import skipped for client "+p.Id+": "+e.Message);}
    }
    public override void OnEvent(GameEvent e){
        if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterDestroyed||e.Type==EventType.CharacterSelect)HookExt.ClearClient(e.ClientId);
        if(!enabled)return;
        if(e.Type==EventType.Tick&&!initialized){
            initialized=true;foreach(var p in Server.Players)Import(Server.GetPlayer(p.Id));
        }else if(e.Type==EventType.CharacterSelect)Import(e.Player);
    }
    public override void OnLoad(){
        foreach(var e in GameFiles.ReadIni(GameFiles.PluginConfig("hookext.cfg")))
            if(e.Section.Equals("General",StringComparison.OrdinalIgnoreCase)&&e.Key.Equals("managed_enabled",StringComparison.OrdinalIgnoreCase))
                enabled=IndustryData.Yes(IndustryData.Clean(e.Value));
        Log("HookExt managed API ready; automatic legacy import "+(enabled?"ON":"OFF"));
    }
}
