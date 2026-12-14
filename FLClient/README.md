# Native warehouse panes — development audit v0.3.1

This branch removes the v0.3 lower overlay completely. The client audit hooks
the two original windows separately, without changing their labels, lists,
inputs, market functions or ship data. It requests a read-only warehouse
snapshot on window entry and records the real native control tree, coordinates,
vtable types and selection field. No buy, sell, deposit or withdrawal requests
are sent by this client. The current server v0.3 remains usable.

## Layout contract for the next native binding

* NPC dealer: original merchant on the right, warehouse replaces the ship
  inventory presentation on the left. Central native quantity/confirmation UI.
  Purchase and sale use the local warehouse, not the ship hold.
* Docked personal inventory: original ship inventory on the left, warehouse
  on the right. Center controls load/unload with hold and ammo validation.
* In space: ordinary personal inventory only.
* Five categories, original item images and names, native scrolling and controls.
  No bottom overlay, no fake cargo entries or market prices.

Static evidence from the supplied PE32: NN_Dealer vtable 0x5D192C/update
0x47FEF0; NN_Inventory vtable 0x5D0EEC/update 0x47B310; dealer+0x974
links the paired inventory, inventory+0x360 links back. The common row widgets
are ItemName01..05, ItemQuantity01..05, ItemView01..05, ItemMesh1..5,
ItemButton1..5, etc. Native filters exist. The live UI tree must be checked
because the child hierarchy, actual geometry and widget availability vary by
context. Do not replace displayed rows until the backing native handlers are
routed safely.

Server preparation: WH2 select <shop|cargo|local> <archetype-id> returns one
verified row and a one-use ticket; the existing act endpoint revalidates the
ticket. Direct purchase never calls AddCargo. Direct sale is not implemented.

## Optional one-pass diagnostic

Close game; replace client FLClientWarehouse.dll with this audit DLL. No
server update required for the audit. Existing dacom.ini entry can stay.
Open Commodity Trader, click two different real goods; close dealer, open
personal inventory on a docked planet, click an actual unmounted cargo item,
close inventory and launch to space; open personal inventory again. Close
game and send EXE/FLClientWarehouse.log. This version does NOT display the
new warehouse panes; it is an ABI/transport audit. Older logs may be in
FLClientProbe.log due to the v0.3 filename bug. No actual game data files
bundled. CI verifies only compilation and the protocol parser, not live ABI.
