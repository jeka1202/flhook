#ifndef FL_WAREHOUSE_STOCK_SELECTION_HPP
#define FL_WAREHOUSE_STOCK_SELECTION_HPP
#include <algorithm>
#include <cstdint>
#include <string>

namespace warehouse_stock {
enum class View { Trade, Transfer };
enum class Side { Left, Right };
enum class Route { Sell, Buy, Deposit, Load };

inline Route route(View view, Side side) {
    if (view == View::Trade) return side == Side::Left ? Route::Sell : Route::Buy;
    return side == Side::Left ? Route::Deposit : Route::Load;
}
inline const char* selectMode(Route r) {
    switch (r) {
    case Route::Sell: return "sell";
    case Route::Buy: return "shop";
    case Route::Deposit: return "cargo";
    case Route::Load: return "local";
    }
    return "";
}
inline bool usesCredits(Route r) { return r == Route::Buy || r == Route::Sell; }

// Capture the selection from the stock row binding, not from the rendered
// label or row index. Increment generation on page/category/view/base changes.
struct RowKey {
    std::uint64_t generation;
    std::uint32_t baseId, archetypeId;
    View view;
    Side side;
};
inline bool sameRow(const RowKey& a, const RowKey& b) {
    return a.generation == b.generation && a.baseId == b.baseId &&
           a.archetypeId == b.archetypeId && a.view == b.view && a.side == b.side;
}
struct Quote {
    RowKey forRequest;  // Bind this to the matching select request, not the live UI.
    std::uint32_t responseBase, responseArchetype;
    Route responseRoute;
    std::uint64_t available;
    std::uint32_t serverLimit, price, credits;
    std::uint64_t receivedAtMs, expiresAtMs;
    std::string ticket;
};
inline bool validTicket(const std::string& ticket) {
    if (ticket.size() != 32) return false;
    for (char c : ticket)
        if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
    return true;
}

class Selection {
public:
    void reset() { ready_ = false; quote_.ticket.clear(); }

    bool accept(const RowKey& current, const Quote& quote) {
        reset();
        if (!current.baseId || !current.archetypeId || !sameRow(current, quote.forRequest) ||
            current.baseId != quote.responseBase || current.archetypeId != quote.responseArchetype ||
            route(current.view, current.side) != quote.responseRoute ||
            !quote.available || !quote.serverLimit || quote.serverLimit > 100000 ||
            !validTicket(quote.ticket) || quote.ticket == lastUsedTicket_ ||
            quote.expiresAtMs <= quote.receivedAtMs ||
            quote.expiresAtMs - quote.receivedAtMs > 120000 ||
            (usesCredits(quote.responseRoute) ? quote.price == 0 : quote.price != 0))
            return false;
        quote_ = quote;
        ready_ = true;
        return true;
    }

    // cargoFit is the number of units that fit right now, not volume or
    // total hold capacity. Only Load consumes space; pass zero if unknown.
    std::uint32_t maximum(const RowKey& current, std::uint64_t nowMs,
                          std::uint32_t cargoFit) const {
        if (!ready_ || !sameRow(current, quote_.forRequest) ||
            nowMs < quote_.receivedAtMs || nowMs >= quote_.expiresAtMs)
            return 0;
        auto cap = (std::min<std::uint64_t>)(quote_.available, quote_.serverLimit);
        if (quote_.responseRoute == Route::Buy)
            cap = (std::min<std::uint64_t>)(cap, quote_.credits / quote_.price);
        if (quote_.responseRoute == Route::Load)
            cap = (std::min<std::uint64_t>)(cap, cargoFit);
        return static_cast<std::uint32_t>(cap);
    }

    // Consume before sending. A timeout is not permission to retry a trade;
    // refresh both panes for reconciliation with the authoritative server.
    bool take(const RowKey& current, std::uint64_t nowMs, std::uint32_t cargoFit,
              std::uint32_t units, std::string& command) {
        command.clear();
        if (!units || units > maximum(current, nowMs, cargoFit)) return false;
        command = "act " + quote_.ticket + " " + std::to_string(current.archetypeId) +
                  " " + std::to_string(units);
        lastUsedTicket_ = quote_.ticket;
        reset();
        return true;
    }

private:
    Quote quote_{};
    std::string lastUsedTicket_;
    bool ready_ = false;
};
} // namespace warehouse_stock
#endif
