// 한 조건 종류를 통과하는 규칙(RULE-002 BR-13): 그 종류를 쓰지 않는 규칙과 요청 값이 가리키는 집합의 합집합.
// 맞는 집합이 둘 이하면(가장 흔한 경우) 작업 집합을 단어 한 번 훑기로 좁히고, 그보다 많으면 비트 집합에 모읍니다.
#pragma once

#include <cstddef>

#include "rule_bits.h"

namespace purplex_rules {

class PassingRules {
  public:
    explicit PassingRules(std::size_t words) noexcept : spill_(words, UnsetBits{}) {}

    void reset(const RuleWords& open) noexcept;
    void unite(const RuleSet& set) noexcept;
    // `rules` 에서 통과하지 못한 규칙을 뺍니다.
    void narrow(RuleBits& rules) noexcept;

  private:
    void spill() noexcept;

    const RuleWords* open_ = nullptr;
    const RuleSet* first_ = nullptr;
    const RuleSet* second_ = nullptr;
    bool spilled_ = false;
    RuleBits spill_;
};

} // namespace purplex_rules
