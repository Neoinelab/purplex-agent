// 순수 코어의 판정 진입점(내보낸 evaluate 함수 뒤의 코드)으로 가는 테스트 다리.
// 구현자를 위한 계약: 헤더 purplex-rules/core/policy_evaluate.h가 네임스페이스 purplex_rules에 다음을 선언한다.
//   std::int32_t evaluate_ldap(const PurplexRulesPolicy*, const PurplexRulesLdapRequest*, PurplexRulesDecision*) noexcept;
//   std::int32_t evaluate_rpc(const PurplexRulesPolicy*, const PurplexRulesRpcCall*, PurplexRulesDecision*) noexcept;
// 상태와 판정 규칙은 내보낸 함수와 정확히 같다(BR-38..BR-40).
// 정책은 DLL의 컴파일 함수에서 오며 코어는 읽기만 한다.
#pragma once

#include <cstdint>

#include "purplex_rules.h"

#if defined(PURPLEX_RULES_TESTS_HAVE_CORE)
#    include "policy_evaluate.h"
#endif

namespace rules_test {

inline constexpr std::int32_t kCoreMissing = -1000;

inline std::int32_t core_evaluate(
        const PurplexRulesPolicy* policy,
        const PurplexRulesLdapRequest* request,
        PurplexRulesDecision* decision
) {
#if defined(PURPLEX_RULES_TESTS_HAVE_CORE)
    return purplex_rules::evaluate_ldap(policy, request, decision);
#else
    static_cast<void>(policy);
    static_cast<void>(request);
    static_cast<void>(decision);
    return kCoreMissing;
#endif
}

inline std::int32_t core_evaluate(
        const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision
) {
#if defined(PURPLEX_RULES_TESTS_HAVE_CORE)
    return purplex_rules::evaluate_rpc(policy, call, decision);
#else
    static_cast<void>(policy);
    static_cast<void>(call);
    static_cast<void>(decision);
    return kCoreMissing;
#endif
}

} // namespace rules_test
