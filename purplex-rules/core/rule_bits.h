// 결정에 쓰는 규칙 번호 집합(RULE-002 5 "색인"). 정책이 저장하고 결정은
// 8,192규칙 한도에 맞춘 고정 크기 비트 집합으로 일하므로 힙이 필요 없고(Q2) 각각 약 1 KiB다.
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <vector>

#include "document_limits.h"

namespace purplex_rules {

inline constexpr std::size_t kRuleWords = (kMaxRuleCount + 63) / 64;

// 정책의 규칙마다 비트 하나이며 규칙 순서다.
using RuleWords = std::vector<std::uint64_t>;

std::size_t words_for(std::size_t rule_count) noexcept;

// 값 하나에 나열된 규칙: 적으면 규칙 번호, 많으면 워드.
class RuleSet {
  public:
    RuleSet() = default;
    // `members`는 오름차순이며 중복이 없다.
    RuleSet(std::vector<std::uint16_t> members, std::size_t words);

    bool empty() const noexcept {
        return members_.empty() && words_.empty();
    }

  private:
    friend class RuleBits;
    std::vector<std::uint16_t> members_;
    RuleWords words_;
};

// RuleBits 를 비우지 않고 만듭니다. 첫 연산이 fill·assign·assign_open_or 인 작업 집합만 씁니다(판정마다 1 KiB 쓰기를 아낌).
struct UnsetBits {};

// 결정 하나의 작업 집합.
class RuleBits {
  public:
    explicit RuleBits(std::size_t words) noexcept;
    RuleBits(std::size_t words, UnsetBits) noexcept : words_(words < kRuleWords ? words : kRuleWords) {}

    void fill(std::size_t rule_count) noexcept;
    void assign(const RuleWords& set) noexcept;
    void unite(const RuleSet& set) noexcept;
    void unite(const RuleWords& set) noexcept;
    void keep(const RuleBits& set) noexcept;
    void keep(const RuleWords& set) noexcept;
    void remove(const RuleBits& set) noexcept;
    void remove(const RuleSet& set) noexcept;
    // `open`이나 `listed`(nullptr: 없음)에 있는 규칙만 워드를 한 번 훑어 남긴다.
    void keep_open_or(const RuleWords& open, const RuleSet* listed) noexcept;
    // 두 집합이 모두 단어 표현일 때만 한 번에 좁히고 true. 아니면 아무것도 바꾸지 않고 false.
    bool keep_open_or_both(const RuleWords& open, const RuleSet& first, const RuleSet& second) noexcept;
    // `open` 과 `listed`(nullptr 이면 없음)의 합집합으로 바꿉니다. 첫 좁히기를 채우기 없이 한 번에 합니다.
    void assign_open_or(const RuleWords& open, const RuleSet* listed) noexcept;
    // `first` 나 `second` 에 있는 규칙만 남깁니다.
    void keep_either(const RuleWords& first, const RuleWords& second) noexcept;

    bool any() const noexcept;
    bool meets(const RuleSet& set) const noexcept;
    bool meets(const RuleWords& set) const noexcept;
    // 이 집합의 어떤 규칙이 `set`에 없으면 참이다.
    bool has_outside(const RuleWords& set) const noexcept;
    // 두 집합에 모두 있는 가장 낮은 규칙 번호, 없으면 -1.
    std::int32_t lowest_in(const RuleWords& set) const noexcept;

  private:
    // 정책보다 짧은 집합(그렇게 만들지는 않는다)은 닿는 데까지만 센다.
    std::size_t shared(const RuleWords& set) const noexcept {
        return set.size() < words_ ? set.size() : words_;
    }

    std::size_t words_;
    std::array<std::uint64_t, kRuleWords> bits_;
};

} // namespace purplex_rules
