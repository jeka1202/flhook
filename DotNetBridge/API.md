# FLHook.NET v0.2 API reference (experimental)
Target: exact archive FLHook.dll SHA256 7167eb81c20d90ce5e81d5eeec3c90af4e229cab7a77b19b1c16fe71317143ac. Direct server.dll calls require independently checked SHA256 e24d42c5c722dbf03a3af08ccf6da7902c62d69249f07c4e85d4bc327b66a338. Mismatched engine returns error -2, not an unchecked call. Do not disable version guards.
## Plugin model
Drop a C# 5 source file into Plugins, or put all .cs files for one plugin in its own subdirectory. At startup csc.exe compiles to Compiled with source + SDK fingerprint cache. Plugins/*.dll also supported. Compiled is a cache, not a drop-in DLL folder. A failed compilation never loads the stale cached DLL. No restartless reload yet. All plugins are trusted code, not sandboxed. Server APIs run only on the game thread after initialization. Client IDs are reused; do not store Player instances across reconnects. Use OnLoad for initialization, Server.Post to queue a game-thread action when ready, OnUnload for shutdown notification. Server.Post bounded queue 1024 actions, at most 64 drained per 100ms tick. Timers minimum 100 ms; no catch-up after a delayed tick. Long work must run outside game thread and post the result.
## C# methods
Player: Id, Info (Name, System, Base, SystemId, ShipId), Location (BaseId/SystemId/ShipId), Ship, Cash, AddCash, SetCash, Reply (only during current command), SendMessage, SendSystemMessage, SendXml, Cargo, RemainingHold, AddCargo, RemoveCargo, GetReputation, SetReputation, ResetReputation, Save, Kick, Kick(reason), Ban, Kill, Beam, Group, EngineState, ReservedSlot, InCharacterMenu.
Server: GetPlayer, FindPlayer, FindByShip, Players, Info (PlayerCount, Load, NpcDisabled), Broadcast, DisableNpcSpawn, BaseNickname, SystemNickname, BaseHealth, Post.
Ship: Id, Position, Velocity, Hull, Shield, TargetId, SetRelativeHealth (0..1). Direct engine APIs include Location and RemainingHold. No object pointer or C++ STL container crosses managed ABI.
GameApiException.Code: native FLHook error number or engine result; bridge -1 wrong thread/not ready, -2 unsupported operation/export/engine, -3 invalid argument, -4 output buffer limit, -5 native C++ exception. Read snapshots cap at 250 players/group members, 4095 cargo items. Text result fields cap 127 UTF-16 code units. API does not prevent malicious or buggy trusted plugins from changing game state. Never expose admin mutations as public commands without explicit authorization.
## Commands and notifications
[Command("name")] public void Method(Player player) or (Player player, string arguments); bool return also supported. true/void consumes command, false falls through. OnCommand override also supported.
[Event(EventType.PlayerLaunch)] public void Method(GameEvent e); OnEvent override sees all dispatched events. Events are notifications, not cancellation hooks. Nested events and events from a different native thread are skipped. A/B are unsigned payloads; SignedA/SignedB expose signed values. Some callbacks have complex native payloads not yet marshaled.
| Event | ClientId | A | B |
|---|---|---|---|
| Tick | 0 | 0 | 0 |
| Connect, Login, CharacterSelect | client | 0 | 0 |
| Disconnect | client | reason | 0 |
| PlayerLaunch, SystemSwitchOut | client | ship | 0 |
| BaseEnter, BaseExit | client | base | 0 |
| JumpIn | 0 | system | ship |
| LaunchComplete | 0 | base | ship |
| Death | victim | killer | system |
| BaseDestroyed | killer | base object | 0 |
| CashChange, CashSet | client | signed amount | 0 |
| Buy, Sell, Jettison | client | 0 | 0 |
| TradeAccept | client | accepted (0/1) | 0 |
| CharacterCreated, CharacterDestroyed | client | 0 | 0 |
| ItemAdded | client | archetype | signed count |
| ItemRemoved | client | slot | signed count |
| Shutdown | 0 | 0 | 0 |
Death includes Text. JumpIn/LaunchComplete include ship ID; use Server.FindByShip(e.B) if needed. [Every(1000)] public void Timer() runs on server thread approximately every second. Plugin.DataDirectory and protected Log provide per-plugin file directory and logging.
## Example
```csharp
using FLHook.NET;
public sealed class Pilot : Plugin {
    [Command("balance")]
    public void Balance(Player player) { player.Reply("Cash: "+player.Cash); }
    [Event(EventType.PlayerLaunch)]
    public void Launch(GameEvent e) { Log("Ship "+e.A+" launched"); }
    [Every(5000)]
    public void Timer() { Log("Online: "+Server.Info.PlayerCount); }
}
```
## Live test scope
v0.1 confirmed on real server. v0.2 must be tested on isolated server, especially cross-module STL layout, engine calls and mutation APIs. CI fake host verifies calling conventions, payload marshaling, source compilation, cache, events, commands, timers and API round trips; fake server does not prove actual gameplay semantics. NPC creation, arbitrary native pointers, raw memory patches, complete 193-hook coverage, event cancellation and live unload are not part of v0.2.
