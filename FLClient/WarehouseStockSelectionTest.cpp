#include "WarehouseStockSelection.hpp"
#include <cassert>
#include <cstring>
#include <iostream>

using namespace warehouse_stock;
static const char* ticket = "0123456789abcdef0123456789abcdef";
static Quote fixture(RowKey key, std::uint64_t available, unsigned limit, unsigned price) {
    std::string keyTicket(ticket);
    keyTicket.back() = "abcd"[static_cast<unsigned>(route(key.view,key.side))];
    return Quote{key, key.baseId, key.archetypeId, route(key.view,key.side),
                 available, limit, price, 2684, 100, 110100, keyTicket};
}
int main() {
    RowKey buy{12, 120, 777, View::Trade, Side::Right};
    RowKey sell{12, 120, 777, View::Trade, Side::Left};
    RowKey load{13, 120, 777, View::Transfer, Side::Right};
    RowKey deposit{13, 120, 777, View::Transfer, Side::Left};
    assert(!std::strcmp(selectMode(route(buy.view,buy.side)), "shop"));
    assert(!std::strcmp(selectMode(route(sell.view,sell.side)), "sell"));
    assert(!std::strcmp(selectMode(route(load.view,load.side)), "local"));
    assert(!std::strcmp(selectMode(route(deposit.view,deposit.side)), "cargo"));
    assert(!usesCredits(route(load.view,load.side)) && !usesCredits(route(deposit.view,deposit.side)));

    Selection s;
    std::string command;
    assert(s.accept(buy,fixture(buy,100,100,66)));
    assert(s.maximum(buy,101,0)==40); // Buy to base with a full hold.
    assert(!s.take(buy,101,0,41,command) && command.empty());
    assert(s.take(buy,101,0,40,command) && command==std::string("act ")+fixture(buy,100,100,66).ticket+" 777 40");
    assert(!s.take(buy,101,0,40,command) && command.empty());

    assert(!s.accept(buy,fixture(buy,100,100,66))); // Replayed last reply.

    Quote sale = fixture(sell,12,100,15);
    sale.credits = 0;
    assert(s.accept(sell,sale) && s.maximum(sell,101,0)==12); // No cash needed to sell.
    assert(s.accept(load,fixture(load,12,100,0)));
    assert(s.maximum(load,101,8)==8 && s.maximum(load,101,0)==0);
    assert(!s.take(load,101,8,9,command));
    assert(s.take(load,101,8,8,command));
    assert(s.accept(deposit,fixture(deposit,24,15,0)));
    assert(s.maximum(deposit,101,0)==15); // Free space not needed to unload.

    const Quote q = fixture(buy,100,100,66);
    RowKey stale = buy; ++stale.generation;
    assert(!s.accept(stale,q));
    assert(s.accept(buy,q));
    assert(s.maximum(stale,101,50)==0);
    assert(s.maximum(buy,110100,50)==0 && s.maximum(buy,99,50)==0);
    Quote wrong = q; wrong.responseArchetype++;
    assert(!s.accept(buy,wrong));
    wrong = q; wrong.responseBase++;
    assert(!s.accept(buy,wrong));
    wrong = q; wrong.responseRoute = Route::Load;
    assert(!s.accept(buy,wrong));
    wrong = q; wrong.ticket = "-";
    assert(!s.accept(buy,wrong));
    wrong = q; wrong.price = 0;
    assert(!s.accept(buy,wrong));
    assert(!s.accept(load,fixture(load,12,100,66)));
    std::cout << "PASS: four WH2 routes, limits, stale selections, one-use submission\n";
}
