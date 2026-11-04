// 인자가 올바르다고 알려진 뒤의 결정(RULE-002 3.2 ~ 3.7). 정책을 읽기만 하고
// 락을 잡지 않고 할당하지 않는다. 스택에는 1 KiB 규칙 집합 몇 개와, 검색 필터가 있을 때
// 512개 노드 필터 작업 영역이 있다(5 "판정 경로", Q18).
#pragma once

#include <string_view>

#include "policy_model.h"
#include "purplex_rules.h"
#include "rule_bits.h"

namespace purplex_rules {

PurplexRulesDecision decide_ldap(const CompiledRules& rules, const PurplexRulesLdapRequest& request);
PurplexRulesDecision decide_rpc(const CompiledRules& rules, const PurplexRulesRpcCall& call);

// 매치된 규칙과 그중 예외 처리된 규칙(nullptr: 없음)에서 BR-8 ~ BR-12를 적용한다.
// `matched`를 유효한 규칙으로 바꾼다.
PurplexRulesDecision
fold_decision(const CompiledRules& rules, RuleBits& matched, const RuleBits* exempted) noexcept;

inline std::string_view text_of(const PurplexRulesText& text) noexcept {
    return text.length == 0 ? std::string_view{} : std::string_view(text.data, text.length);
}

} // namespace purplex_rules
