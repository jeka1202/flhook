# Warehouse native client integration (WH1)

This branch keeps Warehouse.NET v0.1's actual economy and database. It adds a private machine-readable transport, not a new GUI or a new network server. Native client DLL, offsets and game controls have **not** been built or verified yet. Do not enable ui_enabled on normal players without the matching client receiver.

## Native client direction

Extend the docked game's existing inventory/commodity-trader interface with a dedicated Warehouse button and native item list, quantity control, deposit/retrieve buttons and pagination. Keep the stock dealer separate; no fake market prices or mutations of the existing NPC market. The eventual common native client bridge can support banking, crafting and modular bases too. FLUF's archived AbstractVanillaInterface / HudManager and ShipDealerInterface demonstrate native engine controls, but have hard-coded addresses. Verify the exact installed Freelancer.exe, client DLLs and UI data before choosing or implementing the hook layer. The FLUF dependency has not been added.

## Transport

The matching client sends ordinary private user-command requests via the existing game connection (no typing by the player). The receiver must validate the actual server-origin packet metadata, consume only matching WH1 messages, and not treat arbitrary peer chat as data. Server uses Player.SendXml, i.e. existing HkFMsg path. No new socket, passwords or client-provided account ID. With no receiver, raw frames can appear in chat.

Config: EXE/flhook_plugins/warehouse.cfg, [General], enabled = yes and ui_enabled = yes (experimental; default OFF). Existing commands and cfg files remain untouched.

Request ID: fresh lowercase 32 hex characters. Request: /whui <request> snapshot <cargo|local|assets> <page>. Cargo/local require a normal docked base; assets works anywhere. Page 1..100000. Each snapshot returns at most 20 rows; max one request per 100ms per client. Replies are private XML TEXT messages containing ASCII fields separated by |:

WH1|request|BEGIN|mode|page|baseId|systemId|ticket-or--|rowCount|more|pending|maxTransfer
WH1|request|ROW|index|baseId|systemId|archetypeId|quantity|baseNameB64|nicknameB64
WH1|request|END|rowCount

Strings are standard base64 of UTF-8. Integers are decimal (quantity is signed 64-bit). No state changes on snapshots. Cargo lists verified commodity stacks, local lists current base stock, assets lists all account locations. A new snapshot invalidates the old selection. The native client should stage rows, require matching request ID, count and indices, and apply only a complete BEGIN/ROW/END sequence; otherwise discard and refresh. Do not automatically retry mutations.

Action: /whui <new-request> move <ticket> <archetypeId> <quantity>.
A cargo ticket deposits, a local ticket retrieves. Assets never gets a transfer ticket. The ticket is an opaque single-use server-generated selection, expires after 30 seconds, and is bound to account, character, client, base, page direction, displayed item and quantity. Lifecycle events discard it. Replays, stale quantity or stale base fail. Transfer reuses the existing durable WarehouseStore transaction and saved cargo verification. No new inventory mutation path.

WH1|request|OK|messageB64
WH1|request|ERROR|messageB64

A response timeout is not evidence of failure; refresh both relevant pages without repeating the move. Pending transfers remain administrator-reconciled as in WAREHOUSE_V01.md. A stock snapshot is advisory and never authorizes a server mutation without revalidation.

## Verification

CI exercises the actual server transport with mocked game DLLs and the SQLite ledger. Live client compatibility, actual packet reception, native rendering, input focus, resize, lifecycle and Windows 7 are not yet tested. Client-side native UI construction requires the actual installed game executable and client configuration; do not copy raw addresses from another build.
