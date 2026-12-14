// Managed HookExt lifecycle, no machine-code patching or writes to .fl.
using System;
using FLHook.NET;
public sealed class HookExtension : Plugin {
    private bool initialized;
    private void Import(Player p){
        try{if(!p.InCharacterMenu)HookExt.ImportCharacter(p.Name);}
        catch(Exception e){Log("HookExt import skipped for client "+p.Id+": "+e.Message);}
    }
    public override void OnEvent(GameEvent e){
        if(e.Type==EventType.Tick&&!initialized){
            initialized=true;foreach(var p in Server.Players)Import(Server.GetPlayer(p.Id));
        }else if(e.Type==EventType.CharacterSelect)Import(e.Player);
        else if(e.Type==EventType.Connect||e.Type==EventType.Disconnect||e.Type==EventType.CharacterDestroyed)
            HookExt.ClearClient(e.ClientId);
    }
    public override void OnLoad(){Log("HookExt managed data store; legacy [flhook] is imported read-only.");}
}
