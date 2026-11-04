// LDAP과 RPC가 공유하는 결정 원칙(RULE-002 3.2).
#include "policy_decide.h"

namespace purplex_rules {

PurplexRulesDecision fold_decision(const CompiledRules& rules, RuleBits& matched, const RuleBits* exempted) noexcept {
    std::int32_t exempted_rule = -1;
    if (exempted != nullptr) {
        // BR-12: 예외 처리된 규칙은 유효하지 않으므로 Overrode를 만들지 않는다.
        matched.remove(*exempted);
        const std::int32_t exempted_block = exempted->lowest_in(rules.block);
        exempted_rule = exempted_block >= 0 ? exempted_block : exempted->lowest_in(rules.allow);
    }
    const std::int32_t first_allow = matched.lowest_in(rules.allow);
    const std::int32_t first_block = matched.lowest_in(rules.block);
    // BR-10: 유효한 규칙이 없으면 대표 규칙 없는 감사 허용이다.
    PurplexRulesDecision decision{PURPLEX_RULES_ACTION_ALLOW, 1, 0, -1, exempted_rule, 0};
    if (first_allow >= 0) {
        decision.matched_rule = first_allow; // BR-8: 허용이 이긴다.
        decision.overrode = first_block >= 0 ? 1 : 0;
    } else if (first_block >= 0) {
        decision.action = PURPLEX_RULES_ACTION_BLOCK; // BR-9.
        decision.matched_rule = first_block;
    }
    if (decision.matched_rule >= 0) {
        // BR-11: 대표 규칙의 감사, Overrode, 또는 예외 처리 여부.
        const bool audited = rules.rules[static_cast<std::size_t>(decision.matched_rule)].audit;
        decision.audit = audited || decision.overrode == 1 || exempted_rule >= 0 ? 1 : 0;
    }
    return decision;
}

} // namespace purplex_rules
