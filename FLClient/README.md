# FLClient Warehouse — native Trade / Transfer v0.5 (x86)

Server: existing Warehouse.NET v0.4, with ui_enabled=yes and direct_buy=yes. No database or server DLL replacement.

Install: close Freelancer, replace EXE/FLClientWarehouse.dll, retain the existing dacom.ini library entry.

## Test Transfer

1. Dock and open the original Commodity Trader.
2. Press F8 once while Freelancer is in the foreground. The same stock dealer window switches to Transfer: actual ship cargo on the left, warehouse contents on the right. No new controls are constructed.
3. Select an item in the right warehouse list. The native quantity slider becomes available after a matching WH2 select local quote. Its maximum is capped by stock, server limit, and native free cargo volume, not credits.
4. Set a quantity and click the original TRANSFER button once. The server's existing one-use WH2 act route withdraws into actual ship cargo. Check warehouse, cargo and unchanged credits.
5. Press F8 again to return to Trade. Closing the commodity window also disarms Transfer.

For this first Transfer build only warehouse-to-ship commodity loading is enabled. The reverse transfer and sale from the warehouse remain blocked, not routed through original cargo sale. The stock Inventory icon is not a separate Transfer entry yet; F8 is the temporary entry point.

Log: EXE/FLClientWarehouse.log. Expected entries: Native Transfer mode entered, Transfer quote requested, Native TRANSFER warehouse -> cargo, Warehouse action result. A missing confirmation is never retried automatically. Check the actual warehouse/cargo before retrying or restarting.

CI checks x86 compilation and the server response parser, including zero-price/low-balance withdrawal, wrong-mode rejection, paging, and quote expiry. It does not start the game. Native Transfer rendering and transactions are unverified until the live test.

## Native ABI

Pinned supplied Freelancer.exe SHA-256 74e21e7ee177d605f73361149d552381ebd8693b6ac25dcc4e110677ba778f9a.
Original row render 0x47C740, inventory fill 0x47D2F0, dealer fill 0x482A90, dealer event 0x4822A0, capacity helper 0x4C63E0, detail panel 0x47BA90. Native text resources in resources.dll: TRANSFER 0x48A, BUY 0xBC8, SELL 0xBC9, INVENTORY 0x213F, DEALER 0x2143. The original seller path and original cargo mutation handlers cannot execute a synthetic selection. No synthetic cargo records, market records, or money writes.
