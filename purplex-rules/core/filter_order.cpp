#include "filter_order.h"

#include <cstddef>

#include "folded_text.h"

namespace purplex_rules {

namespace {

constexpr std::uint32_t kWildcardSymbol = kRawByteSymbol + 0x100;

int hex_value(char letter) noexcept {
    if (letter >= '0' && letter <= '9') {
        return letter - '0';
    }
    if (letter >= 'a' && letter <= 'f') {
        return letter - 'a' + 10;
    }
    if (letter >= 'A' && letter <= 'F') {
        return letter - 'A' + 10;
    }
    return -1;
}

// 항목의 심볼. 이스케이프를 먼저 바이트로 바꾼 뒤 바이트를 UTF-8로 읽어 접으므로
// `\c3\85`와 그것이 인코딩하는 글자는 같게 비교된다.
class ItemSymbols {
  public:
    explicit ItemSymbols(std::string_view item) noexcept : item_(item) {}

    bool next(std::uint32_t& symbol) noexcept {
        if (at_ >= item_.size()) {
            return false;
        }
        if (unit_at(at_).wildcard) {
            ++at_;
            symbol = kWildcardSymbol;
            return true;
        }
        char bytes[4] = {};
        std::size_t widths[4] = {};
        std::size_t count = 0;
        for (std::size_t at = at_; count < 4 && at < item_.size(); at += widths[count++]) {
            const Unit unit = unit_at(at);
            if (unit.wildcard || (count > 0 && static_cast<std::uint8_t>(bytes[0]) < 0x80)) {
                break;
            }
            bytes[count] = static_cast<char>(unit.byte);
            widths[count] = unit.width;
        }
        const Utf8Step step = utf8_step(std::string_view(bytes, count), 0);
        for (std::size_t used = 0; used < step.length; ++used) {
            at_ += widths[used];
        }
        symbol = folded_symbol(step);
        return true;
    }

  private:
    struct Unit {
        std::uint8_t byte = 0;
        bool wildcard = false;
        std::size_t width = 1;
    };

    Unit unit_at(std::size_t at) const noexcept {
        const char letter = item_[at];
        if (letter == '*') {
            return Unit{0, true, 1};
        }
        if (letter == '\\' && at + 2 < item_.size()) {
            const int high = hex_value(item_[at + 1]);
            const int low = hex_value(item_[at + 2]);
            if (high >= 0 && low >= 0) {
                return Unit{static_cast<std::uint8_t>(high * 16 + low), false, 3};
            }
        }
        return Unit{static_cast<std::uint8_t>(letter), false, 1};
    }

    std::string_view item_;
    std::size_t at_ = 0;
};

std::string_view item_text(const FilterTree& tree, std::uint16_t node) noexcept {
    const FilterNode& item = tree.nodes[node];
    return tree.text.substr(item.begin, item.length);
}

int compare_items(std::string_view left, std::string_view right) noexcept {
    ItemSymbols a(left);
    ItemSymbols b(right);
    std::uint32_t from_a = 0;
    std::uint32_t from_b = 0;
    while (true) {
        const bool more_a = a.next(from_a);
        const bool more_b = b.next(from_b);
        if (!more_a || !more_b) {
            return static_cast<int>(more_a) - static_cast<int>(more_b);
        }
        if (from_a != from_b) {
            return from_a < from_b ? -1 : 1;
        }
    }
}

template <typename Value> int three_way(Value left, Value right) noexcept {
    return left < right ? -1 : (right < left ? 1 : 0);
}

} // namespace

std::uint64_t filter_item_hash(std::string_view item) noexcept {
    ItemSymbols symbols(item);
    std::uint64_t hash = hash_step(kHashSeed, static_cast<std::uint64_t>(FilterKind::Item));
    std::uint32_t symbol = 0;
    while (symbols.next(symbol)) {
        hash = hash_step(hash, symbol);
    }
    return hash;
}

std::uint64_t filter_list_hash(const FilterTree& tree, std::uint16_t node) noexcept {
    std::uint64_t hash = hash_step(kHashSeed, static_cast<std::uint64_t>(tree.nodes[node].kind));
    for (std::uint16_t child = tree.nodes[node].first; child != kNoFilterNode;
         child = tree.nodes[child].next) {
        hash = hash_step(hash, tree.nodes[child].hash);
    }
    return hash;
}

int compare_filter_nodes(FilterRef a, FilterRef b) noexcept {
    const FilterTree& left = *a.tree;
    const FilterTree& right = *b.tree;
    const FilterNode& one = left.nodes[a.node];
    const FilterNode& other = right.nodes[b.node];
    if (one.kind != other.kind) {
        return three_way(one.kind, other.kind);
    }
    if (one.hash != other.hash) {
        return three_way(one.hash, other.hash);
    }
    if (one.kind == FilterKind::Item) {
        return compare_items(item_text(left, a.node), item_text(right, b.node));
    }
    if (one.count != other.count) {
        return three_way(one.count, other.count);
    }
    std::uint16_t x = one.first;
    std::uint16_t y = other.first;
    while (x != kNoFilterNode && y != kNoFilterNode) {
        const int order = compare_filter_nodes(FilterRef{&left, x}, FilterRef{&right, y});
        if (order != 0) {
            return order;
        }
        x = left.nodes[x].next;
        y = right.nodes[y].next;
    }
    return 0;
}

} // namespace purplex_rules
