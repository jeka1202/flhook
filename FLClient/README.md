# FLClient Warehouse — native Trade / Transfer v0.5.4 (x86)

This client update retains the v0.5.2 server-authoritative hold, v0.5.3 native sale and transfer direction fixes, and native text cleanup.
- Sale total: use the original native price text fields below Quantity, not the warning/status field near SELL. Reuse the native font and layout; format credits with thousands separators. The client log reports the chosen native fields for live verification.
- Transfer direction: the native arrow pair is selected according to the
  source panel (left cargo -> right warehouse, right warehouse -> left cargo).
- Trade: select a commodity in the left warehouse list to display SELL and
  the native quantity control; the right merchant list still selects BUY.
  The server provides the sale quote, validates the one-use ticket, updates
  warehouse stock, and credits the player. No cargo is removed from the ship.
- The old dealer help text is hidden while a custom sale or transfer is shown.
  It is restored before ordinary Trade rendering.

## Install

1. Close Freelancer. Replace EXE/FLClientWarehouse.dll. Keep the dacom.ini entry.
2. If v0.5.2's Warehouse.cs is already installed, do not replace it again.
   Otherwise stop FLServer and install the included
   Server/FLHook.NET/Plugins/Warehouse.cs into the corresponding server path,
   replacing the old source. Restart FLServer.
3. In the existing server EXE/flhook_plugins/warehouse.cfg, ensure:
   enabled = yes, ui_enabled = yes, direct_buy = yes, direct_sell = yes,
   and sell_factor = 0, 1 (or the desired server commodity resale factor).
   The server restricts sales to goods explicitly accepted by this base.
   Do not overwrite the config or database. Restart after changing config.

## Live acceptance

- Trade: select a warehouse commodity on the left. Check that Total appears below Quantity in the stock font and updates as quantity changes. Set quantity one and sell.
  Verify stock -1, correct credit increase and unchanged ship cargo.
- Choose a merchant item on the right and buy to the warehouse as before.
- F8: check transfer right-to-left (load) and left-to-right (deposit).
  Both directions must be visually correct; credits must not change.
- Check full hold rejects loading, while deposit and sale remain independent
  of free hold. Verify the original welcome text stays hidden during custom
  actions, and ordinary Trade works after leaving Transfer.
- A missing or rejected quote never permits an original cargo sale or retry
  of an uncertain transaction. If stock is not accepted at the base, sale is
  disabled. Send FLClientWarehouse.log and server managed log on errors.

Only the commodity trader view is supported by this iteration. No separate
standalone inventory entry or equipment categories are enabled.
CI tests protocol/transaction invariants and builds Windows x86 artifacts,
but cannot verify the actual native arrow rendering or live input.
