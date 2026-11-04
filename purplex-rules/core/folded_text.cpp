#include "folded_text.h"

#include "case_folding.h"

namespace purplex_rules {

std::uint32_t folded_symbol(const Utf8Step& step) noexcept {
    return step.valid ? simple_case_fold(step.value) : kRawByteSymbol + step.value;
}

bool FoldedSymbols::next_wide(std::uint32_t& symbol) noexcept {
    const Utf8Step step = utf8_step(text_, at_);
    at_ += step.length;
    symbol = folded_symbol(step);
    return true;
}

bool FoldedSymbolsBackward::next_wide(std::uint32_t& symbol) noexcept {
    const Utf8Step step = utf8_step_back(text_, end_);
    end_ -= step.length;
    symbol = folded_symbol(step);
    return true;
}

std::uint64_t folded_hash(std::string_view text) noexcept {
    FoldedSymbols symbols(text);
    std::uint64_t hash = kHashSeed;
    std::uint32_t symbol = 0;
    while (symbols.next(symbol)) {
        hash = hash_step(hash, symbol);
    }
    return hash;
}

bool folded_equal(std::string_view left, std::string_view right) noexcept {
    FoldedSymbols a(left);
    FoldedSymbols b(right);
    std::uint32_t from_a = 0;
    std::uint32_t from_b = 0;
    while (true) {
        const bool more_a = a.next(from_a);
        const bool more_b = b.next(from_b);
        if (more_a != more_b) {
            return false;
        }
        if (!more_a) {
            return true;
        }
        if (from_a != from_b) {
            return false;
        }
    }
}

std::vector<std::uint32_t> folded_symbols_of(std::string_view text) {
    std::vector<std::uint32_t> symbols;
    FoldedSymbols reader(text);
    std::uint32_t symbol = 0;
    while (reader.next(symbol)) {
        symbols.push_back(symbol);
    }
    return symbols;
}

FoldedPattern::FoldedPattern(std::string_view text) : symbols_(folded_symbols_of(text)) {
    fallback_.assign(symbols_.size(), 0);
    std::uint32_t border = 0;
    for (std::size_t at = 1; at < symbols_.size(); ++at) {
        while (border > 0 && symbols_[at] != symbols_[border]) {
            border = fallback_[border - 1];
        }
        if (symbols_[at] == symbols_[border]) {
            ++border;
        }
        fallback_[at] = border;
    }
}

bool FoldedPattern::found_in(std::string_view text) const noexcept {
    if (symbols_.empty()) {
        return true;
    }
    FoldedSymbols reader(text);
    std::uint32_t symbol = 0;
    std::size_t matched = 0;
    while (reader.next(symbol)) {
        while (matched > 0 && symbol != symbols_[matched]) {
            matched = fallback_[matched - 1];
        }
        if (symbol == symbols_[matched]) {
            ++matched;
        }
        if (matched == symbols_.size()) {
            return true;
        }
    }
    return false;
}

} // namespace purplex_rules
