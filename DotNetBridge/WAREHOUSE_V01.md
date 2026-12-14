# Warehouse.NET v0.1.0 (FLHook.NET v0.5.0 core)

Experimental independent economy branch. All previous stock plugin sources and original cfg files are preserved. No DynamicMissions work. This release packages the existing x86 bridge, C# SDK, Warehouse.cs and SQLite. No separate server, Python, NuGet, compiler installation or Internet connection is required on the game server; the existing .NET Framework 4.8 and bridge prerequisites still apply.

## Install on a disposable/test server

1. Stop FLServer and back up EXE/FLHook.NET, flhook_plugins/FLBridge.dll and ALL Accts/MultiPlayer saves. Extract this artifact into EXE. Keep original FLHook.dll, server.dll and common.dll unchanged. Retain the reviewed COMMON_SHA256.txt in EXE/FLHook.NET. New warehouse exchange requires the existing common.dll hash gate.
2. Run EXE/FLHook.NET/UNBLOCK.bat. Leave all existing original configs in EXE/flhook_plugins. Copy only the new Defaults/warehouse.cfg to EXE/flhook_plugins/warehouse.cfg if absent. Set enabled = yes. If an earlier warehouse plugin is installed, disable overlapping commands.
3. Restart the server (SDK and native library changed). No new stock plugin opt-ins are required. Use csplugins and the log to see the warehouse ready message. csreload reloads configuration; transactions are synchronous on the game thread.
4. Dock at a normal NPC station/planet. Try /wh cargo, /wh put <nickname> 1, /wh list, /wh get <nickname> 1. Visit another station and confirm the first station's goods cannot be withdrawn there. /wh assets works anywhere on a selected character.

Commands:
- /wh or /warehouse: help.
- /wh cargo: current eligible commodity cargo and numeric IDs (up to 50 lines).
- /wh put <nickname-or-ID> <count|all>: deposit a single commodity.
- /wh get <nickname-or-ID> <count>: retrieve from the current base only.
- /wh list [page]: local stock, 20 entries per page.
- /wh assets [page]: all account assets across locations, read-only from space.
- /wh pending: unresolved transfer ID for this account.
- cswarehousepending: local FLHook console only; list up to 100 unresolved journal entries. No client or remote admin mutation command.

## Ownership, scope, format

V0.1 ownership is the server account ID (SHA256 key), shared by characters on that account, not a transient client ID. This avoids accidental loss or inheritance from character renames/re-creations; transfer records also record the character and base. Different accounts are isolated. Each normal dockable base/planet has a separate warehouse identified by the server's base ID. Proxy bases are excluded. Optional deny_base lines in [General] exclude more locations. No physical teleport of items. No rent/capacity fee; per-item quantity capped at 10^12 and per-operation at 100000 or the configured lower maximum. Quantities in SQLite are signed 64-bit.

Only commodities whose engine good and archetype IDs match and whose cargo is normal, unmounted, nonmission, undamaged are supported initially. Withdrawals must fit current hold volume. Equipment, ammunition, nanobots, batteries, unique/mission/damaged gear, ships, corporate storage, market orders, crafting and finances are later features. This limitation is intentional: the original HkAddCargo can recreate items at full condition, merge mission/nonmission cargo and perform native dock callbacks; blindly storing every cargo type risks loss or duplication.

SQLite database: EXE/FLHook.NET/Data/Economy/economy.sqlite3. Tables economy_schema, warehouse_stock, warehouse_transfer. Preserve the database AND game character saves together when backing up or restoring. The stock table is the available balance, not total reserved goods. Do not edit database live. SQLite is bundled x86, built from pinned official public-domain amalgamation 3.55.0 with loadable extensions omitted and Windows 7 target macros. Windows 7 actual runtime remains untested.

## Transfer durability

Before mutation, confirm selected account, character, normal base and save path, save the character through existing HkSaveChar and read the saved cargo (plain/FLS1). Validate the live count, saved count and capacity. SQLite BEGIN IMMEDIATE + FULL synchronous rollback journal records the intent. Deposit remains uncredited; withdrawal immediately reserves quantity by subtracting it. At most one pending transfer per account. Apply native removal/addition. Recheck identity, exact live count, force native save again and compare persisted cargo, requesting flush without modifying save bytes. Commit final SQLite transaction. The plugin never writes character INI values itself. The native HkSaveChar already uses its own original patch; no new engine patch was added.

There is no distributed atomic transaction with the old game server. A crash, unsupported save format, failed save or ambiguous cargo change can leave a durable prepared row. Do NOT automatically replay, refund, release or complete it based on current cargo alone. The account remains warehouse-transfer locked across reload/restart. /wh pending and cswarehousepending identify the record. The server admin must stop FLServer, back up the DB and saves, review the actual persisted cargo and logs with the recorded before/after counts, and reconcile manually. Reconciliation tooling and account-login freeze policy are not included yet. Players can still use ordinary game systems; the pending warehouse reservation is inaccessible. Never independently restore only game saves or only SQLite. The system reduces duplication risk but is not certified for production.

## Tests

CI compiles and runs all existing v0.5 regressions and warehouse tests using synthetic engine DLLs. Tests exercise local deposit/withdrawal, distinct bases, in-space and insufficient-stock refusal, encoded save verification, persisted pending intent after a simulated ambiguous native failure, and a separate process restart. The real native game save semantics and Windows 7 remain to be tested on a private server before public activation. 
