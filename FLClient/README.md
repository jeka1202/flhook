# FLClient Warehouse — native Trade / Transfer v0.5.2 (x86)

Fixes two issues observed in Freelancer with v0.5.1:
* Warehouse -> ship no longer relies on the client's native capacity helper.
  The server's loadquote command uses the same volume and remaining hold APIs as
  the actual withdrawal; the server repeats all safety checks at commit.
* Stock dealer welcome/help text is masked in Transfer, restored before the
  original UI update and when returning to Trade. Control names masked are
  logged once per window. Live visual verification is required.

## Installation / mandatory two-file update

1. Stop Freelancer and FLServer.
2. Client: replace EXE/FLClientWarehouse.dll using the DLL in this ZIP. Keep
   the existing dacom.ini library entry (or use INSTALL_WAREHOUSE.bat for a
   new installation on the supported exact executable).
3. Server: copy Server/FLHook.NET/Plugins/Warehouse.cs into the server EXE's
   FLHook.NET/Plugins/ directory, replacing the existing Warehouse.cs.
   Do not create a duplicate plugin source. Restart FLServer. Keep the
   original FLBridge.dll, SDK, SQLite database, and warehouse.cfg unchanged.
4. Start the game and dock. Open Commodity Trader and press F8 for Transfer.

The client and server patch must be installed together. The old server accepts
the older select local endpoint but does not implement loadquote. No database
migration or original game binary change is needed.

## Live acceptance

* Select a commodity on the right. With at least one unit of room, the maximum
  must be the server's calculated capacity (bounded by stock and transaction
  limit). Transfer one unit; the cargo increases by one, warehouse decreases
  by one, and credits do not change.
* Select the same commodity on the left; transfer it back. Check both counts.
* Check a completely full hold: server must reject a load, but deposit works.
* In Transfer, the central stock welcome/help text should be absent.
  In Trade, original controls and text must be restored.
* If the server rejects a quote, the UI reports the real server error.
  Missing transaction confirmation is never retried automatically.

This is still limited to commodities in the stock trader F8 Transfer view.
The original standalone inventory icon and other equipment categories are
not wired yet. The stock trader's native interface is reused; no overlays,
fake cargo/market entries, or client money writes are added.

Logs: client EXE/FLClientWarehouse.log, server EXE/FLHook.NET/FLHook.NET.log
(or the existing managed log path). Send both if a live check fails.
CI compiles the client x86 DLL, tests the WH2 parser, builds/tests server
bridge + plugin against mock engine fixtures and checks the SQLite ledger.
CI does not launch Freelancer.
