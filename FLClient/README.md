# FLClient Warehouse — stock commodity trader (Windows x86)

No custom windows, lists, labels, icons, buttons, layout or UI visibility changes. The exact supported Discovery Freelancer.exe is identified by PE headers and call-site signatures; the existing installer checks SHA-256.

The client retains the original commodity trader. It obtains an authenticated game-server WH2 select shop quote for the native selected good (converted by Good2Arch), matching base, archetype, price and credits. The native slider is fed the server-approved affordable quantity rather than the ship hold limit. The native Buy action is redirected to the single-use WH2 act endpoint instead of running the original cargo purchase routine. Selling, equipment dealer, personal inventory and all other stock UI remain original in this version. The original client does not debit cash or fabricate cargo for a redirected purchase.

## Test

Use a disposable character on a test server with Warehouse.NET v0.4, enabled=yes, ui_enabled=yes, direct_buy=yes. Close Freelancer and replace EXE/FLClientWarehouse.dll; the existing installer entry can remain. Select an affordable commodity at Commodity Trader and allow a moment for the WH2 quote. The original maximum should become min(available credits / price, server transfer limit). Select more than the free hold, click the original Buy once, and check /wh list, the displayed credits and actual cargo. Do not repeat a transaction without confirmation.

Inspect FLClientWarehouse.log for "Stock quote accepted", "Native slider maximum", "Native BUY redirected to warehouse" and "Stock purchase result". On quote mismatch, no expanded amount is offered and warehouse purchases are blocked rather than silently duplicated. On missing purchase confirmation, verify /wh list and restart the client; no automatic transaction retry. The native market may refresh on its normal schedule.

CI compiles x86 and validates complete quote parsing, amount limits, wrong-item rejection and quote expiry. It does not run Freelancer itself, so rendering, callback ABI and actual direct buying require a live test. No changes to server source or storage database are needed.

Verified original call sites: 0x480432 -> 0x4837A0 (maximum); 0x482833 -> 0x47EAB0 (buy); 0x483580 (selected GoodId). The unmodified stock slider is updated by the original dealer code.


## Required final layout — two stock dealer modes

The approved design uses the same original three-column NN_Dealer trade screen in both modes. Preserve control geometry, native item rows, icons, selection, scrollbar, slider, arrow button and lower item description.

| | Trade | Transfer |
|---|---|---|
| Left | Base warehouse | Ship cargo |
| Right | Native merchant | Base warehouse |
| Action | BUY / SELL | TRANSFER (arrow indicates direction) |
| Prices, total, indicators | Original | Hidden |
| Cargo gauge | Warehouse indication instead | Original |
| Quantity | Credits and server maximum for buy; stock for sell | Stock and free hold for load; actual cargo for deposit |
| Credits | Server debit/credit | No change |

Do not create additional controls or substitute a standalone inventory window. Existing Warehouse.NET v0.4 WH2 page/select/act supports shop, sell, local and cargo. Never insert warehouse records into actual player cargo or global market state just to display rows.

### Static evidence for the native data adapter

Inspected supplied Freelancer.exe SHA-256 74e21e7ee177d605f73361149d552381ebd8693b6ac25dcc4e110677ba778f9a with objdump. These are static findings, not a tested implementation.

- NN_Inventory update 0x47B310 invokes its list population routine 0x47D2F0 at 0x47B365. Dealer update calls its list routine 0x482A90 at 0x47FF89.
- Both invoke common native row routine 0x47C740 (ret 0x34). Inventory call sites: 0x47D7B6, 0x47DA74, 0x47DBC9. Dealer: 0x482C10.
- Shared UI offsets: category +0x32C, selected index +0x3A4, scroll offset +0x3C4, row count +0x3C8, scrollbar +0x3D0, cached native item pointer +0x4F4. The row routine updates selection-related fields; cosmetic changes alone cannot safely substitute data.
- Dealer list calls 0x437F70 at 0x482B1E to populate a temporary market list. Records contain GoodId at +0 and count-like field at +0x1C. Good2Arch imported through 0x5C6360. The native code frees the temporary list; allocator/ownership ABI must be respected.
- Native selection resolvers: dealer 0x483580, inventory 0x47E790. Native buy call 0x482833; sell call 0x482859 -> 0x47EEA0. Both routes must be adapted consistently with presentation before warehouse-backed rows are enabled.
- Live client log confirms server quote for Basic Alloy and native maximum of 12 at 222 credits with balance 2684. No successful purchase or transfer is proven by that log.

Acceptance requires both modes matching the references, correct selectable/scrollable warehouse rows, correct transaction routing, and a confirmed transfer changing warehouse and cargo but not credits. The current stock-only build is not the finished two-mode UI.
