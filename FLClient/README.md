# Warehouse native Trade / Transfer v0.6 (Windows x86)

Existing server Warehouse.NET v0.4 is unchanged; enabled=yes, ui_enabled=yes, direct_buy=yes, direct_sell=yes. Close Freelancer and replace EXE/FLClientWarehouse.dll; retain dacom.ini.

## Trade
- Select the native merchant row on the right to buy directly into the warehouse as before.
- Select a warehouse row on the left to sell. Native SELL, right-facing arrow, quantity slider, item preview, price and total are reused. The server authorizes a sell ticket; the amount is bounded by real warehouse stock, server maximum and signed 32-bit cash limit. The original engine cargo sale is suppressed.
- Click a merchant row again to return to BUY.

## Transfer
- Open the Commodity Trader and press F8 (one press, or hold briefly if necessary). F8 now uses a thread-local Windows message hook with asynchronous key-state fallback. This is still a temporary entry point.
- Select a warehouse row on the right, set the native slider quantity and click TRANSFER. The left remains actual cargo; amount depends on free hold, stock and server maximum, not cash.
- F8 again returns to Trade. No custom controls. Closing the trader disarms Transfer.
- Corrected native capacity output order: 0x4C63E0 returns total hold first and used volume second.
- Reverse cargo-to-warehouse transfer is not enabled in this version.

## Logs and test
Look for "FLClient Warehouse v0.6 active", "Warehouse F8 message hook installed", "Warehouse F8 received", "Native Transfer mode entered", "Native warehouse sale selected", "Sale quote requested", "Native SELL warehouse -> dealer", "Native TRANSFER warehouse -> cargo", "Warehouse action result".

On a test character, sell a small amount first. Confirm warehouse decreases, credits increase, and cargo is unchanged. Then test transfer; cargo should increase, warehouse decrease, credits stay the same. Never retry an unconfirmed action. Send FLClientWarehouse.log if F8 or an action fails.

CI validates x86 compilation and protocol parser including buy, withdrawal and sell ticket modes, cash overflow, wrong-item/mode rejection, expiry and paging. In-game rendering/selection and actual sell/transfer still need live verification. Executable SHA256 74e21e7ee177d605f73361149d552381ebd8693b6ac25dcc4e110677ba778f9a. No changes to the server database or global client cargo/market records.
