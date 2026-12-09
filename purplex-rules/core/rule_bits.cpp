#include "rule_bits.h"

#include <algorithm>
#include <bit>
#include <utility>

namespace purplex_rules {

namespace {

bool has_bit(const std::uint64_t* words, std::uint16_t rule) noexcept {
    return (words[rule / 64] >> (rule % 64) & 1U) != 0;
}

} // namespace

std::size_t words_for(std::size_t rule_count) noexcept {
    return (rule_count + 63) / 64;
}

RuleSet::RuleSet(std::vector<std::uint16_t> members, std::size_t words) {
    // 긴 목록은 워드보다 합치는 비용이 더 크다.
    if (members.size() <= words) {
        members_ = std::move(members);
        return;
    }
    words_.assign(words, 0);
    for (const std::uint16_t rule : members) {
        words_[rule / 64] |= std::uint64_t{1} << (rule % 64);
    }
}

RuleBits::RuleBits(std::size_t words) noexcept : words_(words < kRuleWords ? words : kRuleWords) {
    for (std::size_t word = 0; word < words_; ++word) {
        bits_[word] = 0;
    }
}

void RuleBits::fill(std::size_t rule_count) noexcept {
    for (std::size_t word = 0; word < words_; ++word) {
        const std::size_t first = word * 64;
        const std::size_t left = rule_count > first ? rule_count - first : 0;
        bits_[word] = left >= 64 ? ~std::uint64_t{0} : (std::uint64_t{1} << left) - 1;
    }
}

void RuleBits::assign(const RuleWords& set) noexcept {
    const std::size_t known = shared(set);
    for (std::size_t word = 0; word < known; ++word) {
        bits_[word] = set[word];
    }
    for (std::size_t word = known; word < words_; ++word) {
        bits_[word] = 0;
    }
}

void RuleBits::unite(const RuleSet& set) noexcept {
    if (!set.words_.empty()) {
        unite(set.words_);
        return;
    }
    for (const std::uint16_t rule : set.members_) {
        bits_[rule / 64] |= std::uint64_t{1} << (rule % 64);
    }
}

void RuleBits::unite(const RuleWords& set) noexcept {
    const std::size_t known = shared(set);
    for (std::size_t word = 0; word < known; ++word) {
        bits_[word] |= set[word];
    }
}

void RuleBits::keep(const RuleBits& set) noexcept {
    for (std::size_t word = 0; word < words_; ++word) {
        bits_[word] &= set.bits_[word];
    }
}

void RuleBits::keep(const RuleWords& set) noexcept {
    const std::size_t known = shared(set);
    for (std::size_t word = 0; word < known; ++word) {
        bits_[word] &= set[word];
    }
    for (std::size_t word = known; word < words_; ++word) {
        bits_[word] = 0;
    }
}

void RuleBits::keep_open_or(const RuleWords& open, const RuleSet* listed) noexcept {
    if (listed == nullptr) {
        keep(open);
        return;
    }
    if (!listed->words_.empty()) {
        const std::size_t known = std::min(shared(open), listed->words_.size());
        for (std::size_t word = 0; word < known; ++word) {
            bits_[word] &= open[word] | listed->words_[word];
        }
        for (std::size_t word = known; word < words_; ++word) {
            bits_[word] = 0;
        }
        return;
    }
    if (listed->members_.size() > kRuleWords) {
        RuleBits passing(words_);
        passing.assign(open);
        passing.unite(*listed);
        keep(passing);
        return;
    }
    // 짧은 번호 목록: 아직 남은 번호를 기억해 두고, 좁힌 뒤 되돌려 놓습니다.
    std::array<std::uint16_t, kRuleWords> kept;
    std::size_t count = 0;
    for (const std::uint16_t rule : listed->members_) {
        if (has_bit(bits_.data(), rule)) {
            kept[count++] = rule;
        }
    }
    keep(open);
    for (std::size_t at = 0; at < count; ++at) {
        bits_[kept[at] / 64] |= std::uint64_t{1} << (kept[at] % 64);
    }
}

bool RuleBits::keep_open_or_both(const RuleWords& open, const RuleSet& first, const RuleSet& second) noexcept {
    if (first.words_.empty() || second.words_.empty()) {
        return false;
    }
    const std::size_t known = std::min({shared(open), first.words_.size(), second.words_.size()});
    for (std::size_t word = 0; word < known; ++word) {
        bits_[word] &= open[word] | first.words_[word] | second.words_[word];
    }
    for (std::size_t word = known; word < words_; ++word) {
        bits_[word] = 0;
    }
    return true;
}

void RuleBits::assign_open_or(const RuleWords& open, const RuleSet* listed) noexcept {
    if (listed == nullptr || listed->words_.empty()) {
        assign(open);
        if (listed != nullptr) {
            unite(*listed);
        }
        return;
    }
    const std::size_t known = std::min(shared(open), listed->words_.size());
    for (std::size_t word = 0; word < known; ++word) {
        bits_[word] = open[word] | listed->words_[word];
    }
    for (std::size_t word = known; word < words_; ++word) {
        bits_[word] = (word < open.size() ? open[word] : 0) | (word < listed->words_.size() ? listed->words_[word] : 0);
    }
}

void RuleBits::keep_either(const RuleWords& first, const RuleWords& second) noexcept {
    const std::size_t known = std::min(shared(first), shared(second));
    for (std::size_t word = 0; word < known; ++word) {
        bits_[word] &= first[word] | second[word];
    }
    for (std::size_t word = known; word < words_; ++word) {
        bits_[word] &= (word < first.size() ? first[word] : 0) | (word < second.size() ? second[word] : 0);
    }
}

void RuleBits::remove(const RuleBits& set) noexcept {
    for (std::size_t word = 0; word < words_; ++word) {
        bits_[word] &= ~set.bits_[word];
    }
}

void RuleBits::remove(const RuleSet& set) noexcept {
    if (!set.words_.empty()) {
        const std::size_t known = shared(set.words_);
        for (std::size_t word = 0; word < known; ++word) {
            bits_[word] &= ~set.words_[word];
        }
        return;
    }
    for (const std::uint16_t rule : set.members_) {
        bits_[rule / 64] &= ~(std::uint64_t{1} << (rule % 64));
    }
}

bool RuleBits::any() const noexcept {
    for (std::size_t word = 0; word < words_; ++word) {
        if (bits_[word] != 0) {
            return true;
        }
    }
    return false;
}

bool RuleBits::meets(const RuleSet& set) const noexcept {
    if (!set.words_.empty()) {
        return meets(set.words_);
    }
    for (const std::uint16_t rule : set.members_) {
        if (has_bit(bits_.data(), rule)) {
            return true;
        }
    }
    return false;
}

bool RuleBits::meets(const RuleWords& set) const noexcept {
    const std::size_t known = shared(set);
    for (std::size_t word = 0; word < known; ++word) {
        if ((bits_[word] & set[word]) != 0) {
            return true;
        }
    }
    return false;
}

bool RuleBits::has_outside(const RuleWords& set) const noexcept {
    const std::size_t known = shared(set);
    for (std::size_t word = 0; word < known; ++word) {
        if ((bits_[word] & ~set[word]) != 0) {
            return true;
        }
    }
    for (std::size_t word = known; word < words_; ++word) {
        if (bits_[word] != 0) {
            return true;
        }
    }
    return false;
}

std::int32_t RuleBits::lowest_in(const RuleWords& set) const noexcept {
    const std::size_t known = shared(set);
    for (std::size_t word = 0; word < known; ++word) {
        const std::uint64_t both = bits_[word] & set[word];
        if (both != 0) {
            return static_cast<std::int32_t>(word * 64 + static_cast<std::size_t>(std::countr_zero(both)));
        }
    }
    return -1;
}

} // namespace purplex_rules
