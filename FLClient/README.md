# FLClient.NET Warehouse: native paired UI (Windows x86)

This is the client for Warehouse.NET v0.4 and the WH2 paired-pane protocol. It replaces the presentation inside the stock `NN_Dealer` and docked `NN_Inventory`, not with a separate window. This is a test build: CI checks the DLL and WH2 parser, not rendering or mouse input in Freelancer. Item-specific original icons are not implemented in this build; category icons are used.

## First test: Commodity Trader

Use an isolated test client, test server with Warehouse.NET v0.4 (paired snapshots and direct sales), and a disposable character. Do not start on a live server.

1. Close Freelancer and FLServer. Extract the client package into the test client's `EXE` directory and run `INSTALL_WAREHOUSE.bat`. The installer checks the exact game executable and supporting DLLs and backs up `dacom.ini`. Stop on a hash mismatch; don't bypass it.
2. Log in, dock and open **Commodity Trader**. Expect **Warehouse** on the left and **Merchant** on the right. Check that the base name, credits, two lists, and native Close control appear. The warehouse UI only replaces the original controls after a valid WH2 response.
3. Select a cheap item on the right and buy one unit. Expect the warehouse count to increase, credits to decrease by the displayed total, and the ship hold to remain unchanged.
4. Select that item on the left and sell one unit. Expect the warehouse count to decrease, credits to increase by the sale price, and the ship hold to remain unchanged. Close and reopen the dealer to confirm the saved result.
5. On failure, keep one screenshot and `EXE/FLClientWarehouse.log`. “paired native UI ready” only confirms the client hooks loaded; “Warehouse trade pair requested” confirms the dealer handler ran, not that the server returned a valid snapshot. Do not repeat a transaction after a missing confirmation; refresh and inspect the quantities first.

To disable the warehouse client, close the game and run `REMOVE_WAREHOUSE.bat`. It removes the client DLL's loader entry, not the files. The original `dacom.ini.flclient-original` backup is retained; uninstall does not re-enable the older probe automatically.
