// 내보낸 평가 함수 뒤의 순수 코어 결정 진입점(RULE-002 BR-38 ~ BR-40).
// 인자 오류는 -1, 중간에 던져진 것은 -2 또는 -3을 주며 0이 아닌 모든 상태는
// 결정을 BR-40의 fail-open 답으로 채운다.
#pragma once

#include <cstdint>

#include "purplex_rules.h"

namespace purplex_rules {

std::int32_t evaluate_ldap(
        const PurplexRulesPolicy* policy,
        const PurplexRulesLdapRequest* request,
        PurplexRulesDecision* decision
) noexcept;

std::int32_t evaluate_rpc(
        const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision
) noexcept;

} // namespace purplex_rules
