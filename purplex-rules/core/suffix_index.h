// LDAP `dn`(RULE-002 BR-20): 요청 DN이 어떤 규칙 값으로 끝나는지, 대소문자 무시.
// 요청은 뒤에서부터 한 번만 읽고 어떤 값이 가진 접미 길이만 조회하므로
// 규칙 수가 늘어도 비용이 늘지 않는다.
#pragma once

#include <cstddef>
#include <string_view>
#include <vector>

#include "passing_rules.h"
#include "value_index.h"

namespace purplex_rules {

class SuffixIndex {
  public:
    SuffixIndex() = default;
    // 이미 대소문자 무시로 합친 값(KeyMatch::Folded인 ValueCollector).
    explicit SuffixIndex(std::vector<IndexedValue> values);

    // `text`로 끝나는 모든 값의 규칙을 더한다.
    void unite_suffixes_of(std::string_view text, PassingRules& rules) const noexcept;

  private:
    std::vector<IndexedValue> values_;
    std::vector<std::size_t> lengths_;          // 값마다 접힌 심볼 수.
    std::vector<std::size_t> distinct_lengths_; // 오름차순.
    HashSlots slots_;
};

} // namespace purplex_rules
