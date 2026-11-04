// 4단계(RULE-001 BR-47 ~ BR-49)와 3단계를 통과한 문서의 조회 목록(BR-51).
#pragma once

#include <cstdint>
#include <string>
#include <vector>

#include "rule_messages.h"
#include "rule_model.h"

namespace purplex_rules {

inline constexpr std::int32_t kLookupAccountName = 1;
inline constexpr std::int32_t kLookupSddlAlias = 2;

struct LookupEntry {
    std::string value;
    std::int32_t kind = 0;
};

// 규칙마다 오류는 최대 하나이며 규칙 순서다.
void check_policy(const RuleDocument& document, MessageList& errors);

// 정규화 전에 에이전트가 OS로 풀어야 하는 이름: 규칙 순서, match가 except보다 먼저, 값은 한 번씩.
std::vector<LookupEntry> lookup_list(const RuleDocument& document);

} // namespace purplex_rules
