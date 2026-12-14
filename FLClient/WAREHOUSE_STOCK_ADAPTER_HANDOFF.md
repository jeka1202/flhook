# Handoff: stock dealer selection adapter

This branch adds a tested C++ selection/transaction adapter. It does not patch or ship a DLL. The working stock purchase client and server are unchanged. Cherry-pick the two code commits (or copy the two files) when wiring the native row adapter. No original game binaries are included.

## Wire the existing screen, not new controls

- Trade: left warehouse -> `sell`, right merchant -> `shop`. Transfer: left ship -> `cargo`, right warehouse -> `local`. Use the same native row, scrollbar, slider, action control and description UI for both.
- Build the presentation with the complete WH2 `pair` snapshot for the active base/category/pages. Do not treat its five-row pages as the complete stock: consume `more` and maintain a separate native-scroll/page mapping. Keep the displayed snapshot independent of transaction tickets. Never add dummy rows to actual cargo or global market state.
- Bind each visible stock row to a stable native GoodId and the exact WH2 archetype. `ROW` carries an archetype, not a GoodId. Do not cast it into a GoodId or invent one. Resolve with the client's catalog and verify the round trip through Good2Arch; if a row cannot be resolved, it must not trigger a transaction.
- On focus/row change, use `select` for a fresh bound quote. Capture RowKey at request time, including the generation, and accept only the complete matching reply. Invalidate on changes of base/mode, category/page, native list reload or selected row before an action is possible. Server select/page calls replace server-side tickets, so do not let a passive refresh invalidate the active quote without invalidating it locally too.
- For Buy the limit ignores hold. For Load pass the **item-specific number of units that fit**, not free volume. Quantity must also respect the v0.4 server's equipment, ammo, repair kit and shield battery limits. Current `select local` sends stock quantity, **not** an exact effective load limit: either compute the same caps with authoritative data or add an additive server quote field/version before advertising an exact maximum for every item. Server act remains authoritative. If no reliable bound is available, do not enable that action.
- Send `act` only via the adapter's single-use command. Never fall through to native buy/sell/load with a substituted row. On timeout, refresh state without automatically resending; if needed reconcile stock/cargo/credits first.

## Repeatable check

```sh
g++ -std=c++17 -Wall -Wextra -Wconversion -Werror FLClient/WarehouseStockSelectionTest.cpp -o stock-selection-test
./stock-selection-test
```

Verified in the cloud with GCC, both the strict normal build and UndefinedBehaviorSanitizer. Tests cover all four routes, full-hold buy, cash/stock/cargo caps, stale or mismatched quotes and repeated requests. They do not verify native UI ABI, row insertion, or game behavior. Before release, verify both screenshot layouts and execute the four paths on a disposable character; only Buy/Sell should change credits.
