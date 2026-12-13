# FLHook.NET v0.3 additions
Previous v0.2.1 API remains available (API.md). New direct engine calls use the pinned server.dll SHA256 and return typed GameApiException on errors. Calls require the game thread. New API is experimental until individually tested in Freelancer. NPC behavior controls work on existing objects; NPC/solar creation needs a separate binary-verified construction layer and is NOT implemented. MoveTo relocates in the object's current system, preserving rotation; ForceLand moves a player to a base using the engine. Destroy rejects known player-owned ship IDs; only use on objects your plugin owns. Never apply mutations to arbitrary IDs without validation.

## Additional API (60 native operations)
```csharp
public int Rank
public int Kills
public int MissionSuccesses
public int MissionFailures
public int MoneyToNextRank
public float AssetValue
public uint CharacterLocation
public uint ArchetypeId
public float RelativeHealth
public int ReputationId
public uint GroupSize
public void SetRank(int rank)
public void SetKills(int count)
public void SetMissionSuccesses(int count)
public void SetMissionFailures(int count)
public void ForceLand(uint baseId)
public void MarkObject(uint objectId,bool marked=true)
public void SendNNMessage(uint messageId)
public void PlaySound(uint soundId)
public void CancelMusic()
public void LeaveGroup()
public void RewardGroup(int amount)
public uint ArchetypeId
public uint Type
public uint SystemId
public float Mass
public float RelativeHealth
public int ReputationId
public uint CargoSpaceOccupied
public uint DockingTarget
public uint GoodId
public uint VoiceId
public int BehaviorId
public int StateGraphId
public void DrainShields()
public void MoveTo(Vector3 position)
public void SetInvincible(bool hull,bool shield,float threshold=0)
public void RequestDock(uint objectId)
public void Destroy(bool explode=false)
public void ForceTarget(uint targetId)
public void RemoveForcedTarget(uint targetId)
public void EnableManeuver(int maneuver,bool enabled)
public void EnableAllManeuvers()
public void LockManeuvers(bool locked)
public static uint FullHealth(uint id)
public static uint CargoHoldSize(uint id)
public static int MaxHitPoints(uint id)
public static uint ShipNameIds(uint id)
public static float NavMapScale(uint id)
public static uint SystemNameIds(uint id)
public static uint ResolveNickname(string nickname)
public static uint ResolveSystem(string nickname)
public static uint ResolveBase(string nickname)
public static uint ResolveShip(string nickname)
public static uint ResolveEquipment(string nickname)
public static uint ResolveGood(string nickname)
public static uint ResolveLoadout(string nickname)
public static uint FindObject(uint systemId,string nickname)
public static uint NextSystem(uint previous=0)
public static uint NextBase(uint previous=0)
```
## Hook coverage
193 identifiers catalogued; 167 extra source-derived wrappers, 26 built-in callbacks (including admin command hook). All extra wrappers disabled by default. Rename/copy HOOKS.example.txt to HOOKS.txt and list only the numeric IDs you intend to test. Restart server to change registered native hooks. [Hook(HookId.AllowPlayerDamage)] can call e.Cancel() to deny damage, only if 154 is enabled. Damage list pointers and complex native structures are NOT exposed. Mutable damage amount, raw object creation and all-hooks real-server verification are still pending.

## Reload
Put .cs in FLHook.NET/Plugins. The local FLHook console recognizes csplugins, csreload, csautoon, csautooff. No public chat equivalent. You can alternatively create an empty RELOAD.request file in FLHook.NET. AUTO_RELOAD.txt opts in to periodic source/DLL metadata scans with debounce. Changes compile and stage a new shadow-copied AppDomain. Compilation/validation failures leave the previous generation running. Successful activation unloads the previous domain and calls OnUnload. Source changes can briefly stall the game thread during reload. Only trusted plugins are supported; OnLoad side effects cannot be rolled back, an uncooperative unmanaged call may prevent unload, and state migration must be implemented by the plugin via its DataDirectory. Timer/command registrations and pending jobs belong to each generation. All native callbacks stay in the default domain. PLUGINS_STATUS.txt lists active plugin/command status and experimental subscriptions. Native bridge/core/SDK updates still require a full restart.

## Example
```csharp
using FLHook.NET;
public sealed class Example : Plugin {
    [Command("rank")] public void Rank(Player p) { p.Reply("Rank: "+p.Rank+" Kills: "+p.Kills); }
    [Hook(HookId.AllowPlayerDamage)] public void Damage(HookEvent e) {
        if (e.UInt32(0)==e.UInt32(1)) e.Cancel();
    }
    public override void OnUnload() { Log("Unloaded"); }
}
```
CI validates an isolated fake hook/engine, not every production event or real gameplay behavior. Windows 7 compatibility not verified. Native assembly layout must remain compatible with the pinned MSVC x86 build.

## v0.3.1 correction
The pinned engine implementation of SpaceObj::GetArchetypeID is a Good2Arch conversion. Ship.ArchetypeId now uses Player::GetShipID for the current player-owned ship, or GetGoodID followed by Good2Arch for other objects. Objects without a resolvable good return an error rather than a guessed ID. Archetypes.FromGood(goodId) exposes the conversion explicitly. /csv03 reports each independent read and logs PROBE PASS/FAIL.
