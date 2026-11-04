// 요청 값에서 그 값을 나열한 규칙을 찾는 조회(RULE-002 5 "값 하나로 찾는 축별 표").
// 표는 컴파일 중에 만들며 조회는 읽기만 하고 할당하지 않는다.
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <string>
#include <string_view>
#include <unordered_map>
#include <vector>

#include "rule_bits.h"

namespace purplex_rules {

std::uint64_t mixed_hash(std::uint64_t hash) noexcept;

// 해시에서 항목 번호로 가는 개방 주소법이며 모든 탐색이 끝나도록 절반까지만 채운다.
class HashSlots {
  public:
    void build(const std::vector<std::uint64_t>& hashes);

    template <typename Same> std::int32_t find(std::uint64_t hash, Same&& same) const noexcept {
        if (slots_.empty()) {
            return -1;
        }
        for (std::size_t at = mixed_hash(hash) & mask_;; at = (at + 1) & mask_) {
            const Slot& slot = slots_[at];
            if (slot.entry < 0) {
                return -1;
            }
            if (slot.hash == hash && same(static_cast<std::size_t>(slot.entry))) {
                return slot.entry;
            }
        }
    }

  private:
    struct Slot {
        std::uint64_t hash = 0;
        std::int32_t entry = -1;
    };
    std::vector<Slot> slots_;
    std::size_t mask_ = 0;
};

enum class KeyMatch : std::uint8_t {
    Exact,  // 바이트 그대로(oid, UUID, opnum, 이진 SID).
    Folded, // 대소문자 무시(사용자, 속성).
};

std::uint64_t exact_hash(std::string_view key) noexcept;

struct IndexedValue {
    std::string text;
    RuleSet rules;
};

// 컴파일하는 동안 어떤 규칙이 어떤 값을 나열하는지 모은다. 비교가 무시하는 차이만 있는 값은
// 하나의 항목이 된다.
class ValueCollector {
  public:
    explicit ValueCollector(KeyMatch match) : match_(match) {}

    void add(std::string_view value, std::uint16_t rule);
    std::vector<IndexedValue> take(std::size_t words);

  private:
    struct Listed {
        std::string text;
        std::vector<std::uint16_t> rules;
    };
    KeyMatch match_;
    std::unordered_map<std::string, std::size_t> by_key_;
    std::vector<Listed> listed_;
};

class ValueIndex {
  public:
    ValueIndex() = default;
    ValueIndex(KeyMatch match, std::vector<IndexedValue> values);

    // `key`를 나열한 규칙, 없으면 nullptr.
    const RuleSet* find(std::string_view key) const noexcept;

  private:
    // 요청은 어떤 규칙도 나열하지 않는 SID를 많이 싣고 있으므로(토큰에 그룹이 수십 개) 정확한 키는 먼저
    // 해시와 탐색 대신 두 번 읽기로 끝나는 1,024비트 필터를 만난다.
    static std::size_t presence_bit(std::string_view key) noexcept;

    KeyMatch match_ = KeyMatch::Exact;
    std::vector<IndexedValue> values_;
    HashSlots slots_;
    std::array<std::uint64_t, 16> presence_{};
};

} // namespace purplex_rules
