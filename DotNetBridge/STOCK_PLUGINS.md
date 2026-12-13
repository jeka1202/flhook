# FLHook.NET v0.3.2 — stock plugin pack (experimental)
Based on verified v0.3.1. Four C# sources included; original authors credited in each. Do not load the original native DLLs and their C# replacements at the same time. Stop FLServer, back up FLBridge.dll and FLHook.NET plus the test account directory, extract to EXE, run FLHook.NET/UNBLOCK.bat. Never replace FLHook.dll or server.dll. Exact SHA256 checks remain in effect. Restart server, or use csreload for later C#-only edits. No local C++ compiler needed.
## Commands
| Source | C# file | Commands |
|---|---|---|
| tempban (w0dk4) | TempBan.cs | local FLHook console: tempban <character> <minutes>, tempunban <character>, tempbans |
| getrep (Laz/Alex) | GetRep.cs | /rep, /rep* |
| help_expanded (Laz/Alex) | HelpExpanded.cs | /helpmenu [topic], /helpmenu*, /rules, /rules*, /start, /start* |
| MiscellaneousCommands | MiscellaneousCommands.cs | /freelancer, /refresh, /refresh* |
TempBan resolves a character to account ID with native exports and rejects subsequent login, like the original; existing sessions are not immediately kicked. Expiry and bans persist in the plugin Data directory (an intentional enhancement). Local console is the only supported admin source; socket/in-game admins and legacy TEMPBAN_BAN native plugin communication are not implemented. Do not test banning your only admin account without local console access.
GetRep reads text or BINI initialworld.ini, resolves resource DLL names and displays sorted faction reputation; nickname is the fallback when resources unavailable.
HelpExpanded reads existing EXE/flhook_plugins/laz_help.cfg, or the packaged fallback in FLHook.NET/Defaults. It preserves original menu definitions and command names. The pinned FLHook.dll does NOT export HkChangeIDSString or HkIsOnDeathMenu. Menus are sent as plain chat text, NOT the original client popup; /rules and /start use original infocard IDs when readable, or config entries named rules/start. No fabricated rules or client patch. The alive check is based on character-menu and current base/ship state.
Misc: /freelancer requires docking, sets fc_freelancer reputation to +1. /refresh saves and disconnects the requesting player, waits for the account to go offline, validates account identity, backs up recognized account .fl saves and updates only the Player/tstamp field. FLS1 encoding preserved. Unknown, missing or duplicate timestamps cause abort. All changes staged before replacing; rollback attempted if a replace fails. Backups retained under FLHook.NET/Data/MiscellaneousCommands/MiscellaneousCommands/refresh-backups. Pending refresh jobs are cancelled on hot reload; retry the command after reconnecting. Test ONLY with disposable characters until real-server validation.
## SDK changes
Accounts.Id(character), Accounts.OnlineClient(character), Accounts.SaveDirectory(character). A return value of uint.MaxValue means offline. Plugin.OnAccountLogin(clientId,accountId) returns true to reject; dedicated native hook 43 replaces experimental raw wrapper. Plugin.OnAdminCommand(cmd,arg,value) returns a reply or null; only explicitly allowlisted local console commands are routed. GameFiles.ReadIni (text/BINI), ResourceString, Infocard, PluginConfig.
## Test sequence
1. /cstest and /csv03 in game, csplugins in console: 5 plugins including Welcome.
2. /rep, /helpmenu, /helpmenu commands, /rules, /start.
3. Dock on a test character, /freelancer (changes reputation).
4. In local console: tempban <test-character> 1; disconnect, try reconnect, then tempunban <test-character>; test login again.
5. Back up test account files, dock, /refresh; wait 10 seconds and reconnect. Check log for Successfully refreshed and inspect backups. Never use on production data before validation.
CI uses mock FLHook/server plus synthetic save files and cannot establish live binary/gameplay compatibility. Original plugin features missing above are explicit; this pack is not yet complete 1:1 parity. Windows 7 untested.

## v0.3.3 console display
The active plugin generation is listed at startup (first ready tick) and after successful reload. `csplugins` displays an aligned table of loaded plugins, registered chat command and timer counts. `cscommands` lists registered chat commands grouped by plugin. Local console commands are not included in chat-command counts. A failed reload keeps the previous active generation number. Both views are saved in PLUGINS_STATUS.txt.
