// RULE-002용 테스트 지원: 명세 BR-8..BR-12가 말하는 그대로 규칙별 결과를 하나의 판정으로 접는다.
#pragma once

#include <cstddef>
#include <vector>

#include "reference_engine.h"

namespace rules_test {

enum class Hit {
    kNone,
    kEffective,
    kExempted
};

struct RuleOutcome {
    bool allow = false;
    bool audit = true;
    Hit hit = Hit::kNone;
};

inline PurplexRulesDecision fold_outcomes(const std::vector<RuleOutcome>& outcomes) {
    int first_allow = -1;
    int first_block = -1;
    int exempted_allow = -1;
    int exempted_block = -1;
    for (std::size_t index = 0; index < outcomes.size(); ++index) {
        const auto number = static_cast<int>(index);
        int& slot = outcomes[index].hit == Hit::kExempted
                            ? (outcomes[index].allow ? exempted_allow : exempted_block)
                            : (outcomes[index].allow ? first_allow : first_block);
        if (outcomes[index].hit != Hit::kNone && slot < 0) {
            slot = number;
        }
    }
    const int exempted = exempted_block >= 0 ? exempted_block : exempted_allow;
    PurplexRulesDecision decision{};
    decision.exempted_rule = exempted;
    decision.matched_rule = -1;
    decision.action = PURPLEX_RULES_ACTION_ALLOW;
    decision.audit = 1;
    if (first_allow >= 0) {
        decision.matched_rule = first_allow;
        decision.overrode = first_block >= 0 ? 1 : 0;
        decision.audit = (outcomes[static_cast<std::size_t>(first_allow)].audit || decision.overrode == 1 ||
                          exempted >= 0)
                                 ? 1
                                 : 0;
    } else if (first_block >= 0) {
        decision.action = PURPLEX_RULES_ACTION_BLOCK;
        decision.matched_rule = first_block;
        decision.audit = (outcomes[static_cast<std::size_t>(first_block)].audit || exempted >= 0) ? 1 : 0;
    }
    return decision;
}

inline Hit hit_of(bool matched, bool exempt_items, bool exempted) {
    if (!matched) {
        return Hit::kNone;
    }
    return exempt_items && exempted ? Hit::kExempted : Hit::kEffective;
}

inline PurplexRulesDecision reference_ldap(const std::vector<LdapRuleSpec>& rules, const LdapSpec& request) {
    std::vector<RuleOutcome> outcomes;
    for (const LdapRuleSpec& rule : rules) {
        const Role role = rule.allow ? Role::kAllowRule : Role::kBlockRule;
        const bool matched = ldap_conditions_match(rule.match, request, role);
        const bool exempted =
                rule.exempt.any() && ldap_conditions_match(rule.exempt, request, Role::kExemption);
        outcomes.push_back(RuleOutcome{rule.allow, rule.audit, hit_of(matched, rule.exempt.any(), exempted)});
    }
    return fold_outcomes(outcomes);
}

// RPC에는 면제가 없으므로 맞은 규칙은 모두 유효하다.
inline PurplexRulesDecision reference_rpc(const std::vector<RpcRuleSpec>& rules, const RpcSpec& call) {
    const std::string uuid_text = guid_text(call.uuid);
    std::vector<RuleOutcome> outcomes;
    for (const RpcRuleSpec& rule : rules) {
        outcomes.push_back(
                RuleOutcome{rule.allow, rule.audit, hit_of(rpc_rule_matches(rule, call, uuid_text), false, false)}
        );
    }
    return fold_outcomes(outcomes);
}

inline bool uses_groups(const std::vector<LdapRuleSpec>& rules) {
    return std::any_of(rules.begin(), rules.end(), [](const LdapRuleSpec& rule) {
        return !rule.match.groups.empty() || !rule.exempt.groups.empty();
    });
}

inline bool uses_sids(const std::vector<RpcRuleSpec>& rules) {
    return std::any_of(rules.begin(), rules.end(), [](const RpcRuleSpec& rule) { return !rule.sid.empty(); });
}

} // namespace rules_test
