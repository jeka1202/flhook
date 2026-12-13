using FLHook.NET;
public sealed class WelcomePlugin : Plugin {
    public override bool OnCommand(Player player,string command,string arguments) {
        if(command!="cstest") return false;
        player.Reply("C# plugin works! Client ID: "+player.Id);
        return true;
    }
}
