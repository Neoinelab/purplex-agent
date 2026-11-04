#include "value_index.h"

#include <bit>
#include <cstring>
#include <utility>

#include "folded_text.h"

namespace purplex_rules {

namespace {

std::uint64_t load_word(const char* bytes) noexcept {
    std::uint64_t word = 0;
    std::memcpy(&word, bytes, sizeof word);
    return word;
}

// 접힌 값의 병합 키: 심볼을 각각 네 바이트로 쓴다.
std::string folded_key(std::string_view value) {
    std::string key;
    for (const std::uint32_t symbol : folded_symbols_of(value)) {
        key.append(reinterpret_cast<const char*>(&symbol), sizeof symbol);
    }
    return key;
}

} // namespace

std::uint64_t mixed_hash(std::uint64_t hash) noexcept {
    hash ^= hash >> 33;
    hash *= 0xFF51AFD7ED558CCDULL;
    hash ^= hash >> 33;
    hash *= 0xC4CEB9FE1A85EC53ULL;
    return hash ^ (hash >> 33);
}

// 여덟 바이트 이상의 키는 앞 여덟 바이트와 뒤 여덟 바이트만 해시하므로 SID와 UUID(결정이
// 가장 많이 조회하는 값)에서는 상수 시간이다. 표는 어차피 키 전체를 비교한다.
std::uint64_t exact_hash(std::string_view key) noexcept {
    if (key.size() >= 8) {
        const std::uint64_t head = load_word(key.data());
        const std::uint64_t tail = load_word(key.data() + key.size() - 8);
        return hash_step(hash_step(hash_step(kHashSeed, head), std::rotl(tail, 29)), key.size());
    }
    std::uint64_t hash = kHashSeed;
    for (const char letter : key) {
        hash = hash_step(hash, static_cast<std::uint8_t>(letter));
    }
    return hash;
}

// 정확한 키만 쓴다: 접힌 키는 어차피 접힌 해시가 먼저 필요하다.
std::size_t ValueIndex::presence_bit(std::string_view key) noexcept {
    if (key.size() < 4) {
        return key.empty() ? 0 : static_cast<std::uint8_t>(key.back()) % 1024;
    }
    std::uint32_t head = 0;
    std::uint32_t tail = 0;
    std::memcpy(&head, key.data(), sizeof head);
    std::memcpy(&tail, key.data() + key.size() - 4, sizeof tail);
    const std::uint32_t mixed = (head ^ std::rotl(tail, 7) ^ static_cast<std::uint32_t>(key.size())) * 0x9E3779B1U;
    return mixed >> 22;
}

void HashSlots::build(const std::vector<std::uint64_t>& hashes) {
    if (hashes.empty()) {
        return;
    }
    const std::size_t capacity = std::bit_ceil(hashes.size() * 2);
    slots_.assign(capacity, Slot{});
    mask_ = capacity - 1;
    for (std::size_t entry = 0; entry < hashes.size(); ++entry) {
        std::size_t at = mixed_hash(hashes[entry]) & mask_;
        while (slots_[at].entry >= 0) {
            at = (at + 1) & mask_;
        }
        slots_[at] = Slot{hashes[entry], static_cast<std::int32_t>(entry)};
    }
}

void ValueCollector::add(std::string_view value, std::uint16_t rule) {
    std::string key = match_ == KeyMatch::Folded ? folded_key(value) : std::string(value);
    const auto [found, added] = by_key_.try_emplace(std::move(key), listed_.size());
    if (added) {
        listed_.push_back(Listed{std::string(value), {}});
    }
    std::vector<std::uint16_t>& rules = listed_[found->second].rules;
    if (rules.empty() || rules.back() != rule) {
        rules.push_back(rule);
    }
}

std::vector<IndexedValue> ValueCollector::take(std::size_t words) {
    std::vector<IndexedValue> values;
    values.reserve(listed_.size());
    for (Listed& listed : listed_) {
        values.push_back(IndexedValue{std::move(listed.text), RuleSet(std::move(listed.rules), words)});
    }
    listed_.clear();
    by_key_.clear();
    return values;
}

ValueIndex::ValueIndex(KeyMatch match, std::vector<IndexedValue> values) :
    match_(match),
    values_(std::move(values)) {
    std::vector<std::uint64_t> hashes;
    hashes.reserve(values_.size());
    for (const IndexedValue& value : values_) {
        hashes.push_back(match_ == KeyMatch::Folded ? folded_hash(value.text) : exact_hash(value.text));
        const std::size_t bit = presence_bit(value.text);
        presence_[bit / 64] |= std::uint64_t{1} << (bit % 64);
    }
    slots_.build(hashes);
}

const RuleSet* ValueIndex::find(std::string_view key) const noexcept {
    const bool folded = match_ == KeyMatch::Folded;
    if (!folded) {
        const std::size_t bit = presence_bit(key);
        if ((presence_[bit / 64] >> (bit % 64) & 1U) == 0) {
            return nullptr;
        }
    }
    const std::uint64_t hash = folded ? folded_hash(key) : exact_hash(key);
    const std::int32_t entry = slots_.find(hash, [&](std::size_t at) {
        return folded ? folded_equal(values_[at].text, key) : values_[at].text == key;
    });
    return entry < 0 ? nullptr : &values_[static_cast<std::size_t>(entry)].rules;
}

} // namespace purplex_rules
