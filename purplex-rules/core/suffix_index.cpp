#include "suffix_index.h"

#include <algorithm>
#include <cstdint>
#include <utility>

#include "folded_text.h"

namespace purplex_rules {

namespace {

// 뒤에서 읽은 마지막 심볼의 해시이며 길이가 다르면 구분되도록 개수를 함께 담는다.
std::uint64_t suffix_key(std::uint64_t hash, std::size_t length) noexcept {
    return hash_step(hash, length);
}

} // namespace

SuffixIndex::SuffixIndex(std::vector<IndexedValue> values) : values_(std::move(values)) {
    std::vector<std::uint64_t> hashes;
    for (const IndexedValue& value : values_) {
        FoldedSymbolsBackward reader(value.text);
        std::uint64_t hash = kHashSeed;
        std::size_t length = 0;
        std::uint32_t symbol = 0;
        while (reader.next(symbol)) {
            hash = hash_step(hash, symbol);
            ++length;
        }
        hashes.push_back(suffix_key(hash, length));
        lengths_.push_back(length);
    }
    distinct_lengths_ = lengths_;
    std::sort(distinct_lengths_.begin(), distinct_lengths_.end());
    distinct_lengths_.erase(
            std::unique(distinct_lengths_.begin(), distinct_lengths_.end()), distinct_lengths_.end()
    );
    slots_.build(hashes);
}

void SuffixIndex::unite_suffixes_of(std::string_view text, PassingRules& rules) const noexcept {
    FoldedSymbolsBackward reader(text);
    std::uint64_t hash = kHashSeed;
    std::size_t length = 0;
    std::size_t wanted = 0;
    std::uint32_t symbol = 0;
    while (wanted < distinct_lengths_.size() && reader.next(symbol)) {
        hash = hash_step(hash, symbol);
        ++length;
        if (length != distinct_lengths_[wanted]) {
            continue;
        }
        ++wanted;
        const std::string_view tail = text.substr(reader.position());
        const std::int32_t entry = slots_.find(suffix_key(hash, length), [&](std::size_t at) {
            return lengths_[at] == length && folded_equal(values_[at].text, tail);
        });
        if (entry >= 0) {
            rules.unite(values_[static_cast<std::size_t>(entry)].rules);
        }
    }
}

} // namespace purplex_rules
