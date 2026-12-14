# FLClient Warehouse — stock commodity trader (Windows x86)

No custom windows, lists, labels, icons, buttons, layout or UI visibility changes. The exact supported Discovery Freelancer.exe is identified by PE headers and call-site signatures; the existing installer checks SHA-256.

The client retains the original commodity trader. It obtains an authenticated game-server WH2 select shop quote for the native selected good (converted by Good2Arch), matching base, archetype, price and credits. The native slider is fed the server-approved affordable quantity rather than the ship hold limit. The native Buy action is redirected to the single-use WH2 act endpoint instead of running the original cargo purchase routine. Selling, equipment dealer, personal inventory and all other stock UI remain original in this version. The original client does not debit cash or fabricate cargo for a redirected purchase.

## Test

Use a disposable character on a test server with Warehouse.NET v0.4, enabled=yes, ui_enabled=yes, direct_buy=yes. Close Freelancer and replace EXE/FLClientWarehouse.dll; the existing installer entry can remain. Select an affordable commodity at Commodity Trader and allow a moment for the WH2 quote. The original maximum should become min(available credits / price, server transfer limit). Select more than the free hold, click the original Buy once, and check /wh list, the displayed credits and actual cargo. Do not repeat a transaction without confirmation.

Inspect FLClientWarehouse.log for "Stock quote accepted", "Native slider maximum", "Native BUY redirected to warehouse" and "Stock purchase result". On quote mismatch, no expanded amount is offered and warehouse purchases are blocked rather than silently duplicated. On missing purchase confirmation, verify /wh list and restart the client; no automatic transaction retry. The native market may refresh on its normal schedule.

CI compiles x86 and validates complete quote parsing, amount limits, wrong-item rejection and quote expiry. It does not run Freelancer itself, so rendering, callback ABI and actual direct buying require a live test. No changes to server source or storage database are needed.

Verified original call sites: 0x480432 -> 0x4837A0 (maximum); 0x482833 -> 0x47EAB0 (buy); 0x483580 (selected GoodId). The unmodified stock slider is updated by the original dealer code.
