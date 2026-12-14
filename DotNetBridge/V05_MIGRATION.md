# FLHook.NET v0.5.0 — integrated migration candidates

Based on v0.4.2, isolated branch dotnet-stock-v05. All original EXE/flhook_plugins/*.cfg files stay where they are. This package adds C# modules, not replacement cfg files in flhook_plugins. The previous SDK defaults and v0.4.x flags still apply. Do not delete existing native plugins merely because a managed class with a matching name exists.

Stop the test server, back up FLHook.NET, FLBridge.dll, account saves and existing configs, extract into EXE, run UNBLOCK.bat, restart. Keep the previously reviewed COMMON_SHA256.txt; the original engine DLLs must not be replaced. New candidate modules are disabled unless individually named in FLHook.NET/PORTS_ENABLED.txt (see PORTS_ENABLED.example.txt). No global "all" flag: these are incomplete ports. Duplicate native and managed mutating handlers must never be enabled together.

## Candidate scope, not complete parity

| Original plugin | Implemented in this branch | Still native / missing |
| --- | --- | --- |
| MarketFucker | original watched equipment/base/ship market configuration, sale/buyback tracking from typed callbacks, equipment denial and audit | ship purchase full packet guard, original permaban policy, proof sale callbacks represent committed inventory; do not use as sole anticheat |
| PlayerControl | RepFixer modes and tag rules, NoBuy and good ID restrictions, ship ID audit, coin/dice/position/time, presets, online private/system/group/faction/local chat | full original message history/offline mail, money transfer/cashcode, rename/move/restart, PimpShip, IP bans, ship equipment changes, crash/antijump hooks, admin commands, exact formatting, ship purchase guard |
| BalanceMagic | original DamageAdjust/ArmorScale/BurstFire parser, class damage formula, guarded docked SNAC conversion with reconciliation marker | live DamageList modification, burst fire slot and projectile hooks, killposter transport |
| Cloak | original configured devices, warmup/fuel/cooldown/disruptor radius and shield drain, real SHA-pinned Server.ActivateEquip adapter, lifecycle | exact ClientInfo cloak flag/native interplugin communications, damage/dock cancellation, fuse visuals, admin cloak, live visibility/activation ordering |
| Alley | pirate and group mark commands, ship class / mutually incompatible equipment and license audit | dock restriction, locked ships, permission and race modules, NPC/healing/trade hooks, actual loadout enforcement |
| NPC Control | original NPC/fleet/name parser, fleetlist and csnpcvalidate | real NPC construction, reputation allocation, AI personalities/orders/ownership and teardown |
| DroneBays | original drone/bay parser, mounted bay check, dronetypes, csdronevalidate | actual launch/recovery and NPC AI; no fake object IDs |
| MobileDocking | original module parser, mounted module count, eligibility diagnostics dockcheck/csdockmodules | proxy base transfers, launch position and orientation, carrier lifecycle, jettison/restore; do not land players until these are available |
| PlayerBases | original item/module recipes and tick interval, managed factory queue/consumption algorithm, csrecipes/csrecipe | native persistent base import/spawn, modules, market/client UI, banking, docking, defense, live factory attachment |
| Events | original definition/status import, csevents, eligible combat audit | trade/mining event state, payouts, tracking/export and NPC kills; no currency or status mutations |
| DynamicMissions | source and dependency review | controller lifecycle, trigger/debug hooks and solar packet fix depend on exact content.dll; no managed replacement yet |

MarketFucker and PlayerControl equipment denials use the existing v0.4 purchase guard; ship-package restrictions are logged, not enforced. Native MarketFucker permanently bans some cases; this candidate intentionally does not automatically ban. Check actual client request ordering and game state before enforcement. The new Buy/Sell events carry A=good/archetype ID, B=signed count from the original SDK structs, zero if unreadable. After callbacks do not prove economic commit. Existing listeners ignoring payloads continue to work.

Cloak uses the original exported Server data and ActivateEquip method verified in the archived native cloak.dll imports. The native bridge checks the current selected ship and mounted equipment slot before calling. The fixture verifies the ABI call shape, not the real game effect. Configured cooldown is enforced in the candidate; the original parses but does not consistently use it. No raw executable patches added.

The pure factory model follows the original one material consumption per tick, waits for inventory and storage, then emits one output. It is not connected to persistent player bases yet. NPC/drone catalogs and docking/event diagnostics must not be mistaken for working replacements. Do not run native and candidate duplicate commands together unless you deliberately accept dispatch priority and the candidate is read-only.

CI uses synthetic pinned-compatible DLLs. Includes previous regressions plus enabled candidate config fixtures for watched-market sale/buyback, NoBuy, mounted drone catalog, saved preset, local console fleet/recipe/event listing and real mock ActivateEquip call. No live testing of the new modules is implied. The user must retain legacy HookExt until its dependent native plugins are replaced.
