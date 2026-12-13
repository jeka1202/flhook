# FLHook.NET v0.4.0 — stock plugin migration, stage A

This branch is based on the live-tested v0.3.3. The previous branch dotnet-stock-plugins is unchanged. It includes six stock plugin ports (the four previous ports, Conn, CommodityLimit), plus the Welcome example. This is a candidate for live testing, not full compatibility with every original stock plugin.

## Installation and configuration

Stop FLServer, back up EXE/FLHook.NET, flhook_plugins/FLBridge.dll and the account saves, then extract into EXE. Run FLHook.NET/UNBLOCK.bat. Do not replace FLHook.dll or server.dll. These are the same SHA256-pinned binaries as v0.3.3. The two new configurations shipped under FLHook.NET/Defaults are disabled by default. Existing EXE/flhook_plugins/conn.cfg and commodity_restrictions.cfg override the defaults; existing enabled configurations will be used. For the first test, use a private server and explicitly disable any duplicate native Conn or CommodityLimit plugins. Enable each candidate separately on that test server. Restart after replacing native or SDK DLLs; csreload reloads managed plugins/config only.

## Conn (original: MadHunter)

The original conn_plugin is the Connecticut transfer plugin, not a latency/connection monitor.
Commands: /conn and /return. The configured target base/system and restricted system are taken from [General] in conn.cfg. With a selected character docked at a regular base, /conn arms transfer on the next PlayerLaunch_AFTER. The character must carry no commodities (not simply have an empty hold), checked both when arming and when launching. /return works from the configured target base only. The origin nickname is stored in an account-and-character-specific file in the plugin data directory; it survives restart/reload. The armed action itself is cancelled on reload, disconnect, character selection, death or a different base entry. Transfer uses the existing HkBeam API, which performs cross-system character reload as in the original implementation. A return point is removed only after a successful, confirmed landing. If the engine cannot confirm the destination, the return point is retained. The original HookExt persisted conn.retbase values are not imported, and custom-base integration (CUSTOM_BASE_BEAM, CUSTOM_BASE_IS_DOCKED) is not implemented. The DefaultBase setting is retained in the sample but unused, matching its lack of use in original Main.cpp.

## CommodityLimit (original: Alley)

This is a purchase permission plugin, not a cargo-quantity cap. It reads the original [config] enabled and repeated [commodity] sections: commodity = good nickname, id = permitted ship nickname, tag = permitted substring in the character name. Matching a ship OR a character tag grants permission, using the current ship archetype from the pinned server API instead of HookExt's previously recorded ship ID. Unknown ship identity cannot grant permission. Configured invalid/duplicate IDs are logged and block purchases until corrected; turn off the config explicitly if it is not applicable to your mod.

SDK: Plugin.DenyPurchase(Player player, uint baseId, uint goodId, int count). The native bridge copies the 16-byte SGFGoodBuyInfo (verified against the archived SDK header), and uses the return code to stop the original purchase. Follow-up matching ReqAddItem and the next nonpositive ReqChangeCash are suppressed by a short-lived native guard, including across managed reload. A new purchase, unrelated item, sell, launch, base exit, disconnect or character select clears the guard. It expires in five seconds. This is intentionally narrower than the original plugin's broad suppression. Verify the real client request ordering, item count and credit balance on a disposable character before production. Unverified engine disables the typed purchase policy; do not rely on it as an anticheat boundary. This plugin does not control cargo transferred by other mechanisms. The three bounded purchase callbacks (66,86,88) are registered even without HOOKS.txt; the rest of the experimental raw hooks remain opt-in. Raw hook arguments and cancellation are preserved for other subscribers; denied purchase sequences take precedence.

## New SDK operations

Market.IsCommodity(uint archetype) and Market.Price(uint baseId, uint goodId). The exact decorated imports were checked against the compiled original conn.dll/autobuy.dll. The pinned server.dll must be verified and export the function; unavailable operations throw. Price alone does not prove that a good is offered, or that a player meets market rank/reputation requirements. It is not an automatic purchase API.

## Remaining group

AutoBuy: the original reads launcher/ammo/ship and market data; also performs automatic repair and stackable-launcher handling. A faithful port needs verified base inventory and reputation checks, ship ammo limits, equipment volume, repair prices and transaction behavior. No automated debit/cargo mutations have been added yet.
MineControl: the original suppresses the default MineAsteroid and rock collision path, resolves server-side lootable zones via common.dll CmnAsteroid, tracks reserve/regeneration, bonuses, projectile and equipment validation. Do not cancel these events until the server-side zone ABI and replacement payout path are verified. The original native plugin is not replaced in this stage.

CI tests: prior 0.3.3 regression suite, simulated permitted/denied/unrelated purchases and follow-up add/cash callbacks, blocked transfer carrying commodities, round trip and one-shot return. Live server validation remains required.
