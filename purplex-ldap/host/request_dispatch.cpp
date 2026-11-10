#include "request_dispatch.h"

namespace purplex_ldap {

void finish_audit(RequestEvent& event, const PolicyDocument& policy, const PurplexRulesDecision& decision) {
    event.ruleset_hash = policy.hash;
    event.action = decision.action == PURPLEX_RULES_ACTION_BLOCK ? "Blocked" : "Allowed";
    event.overrode = decision.overrode != 0;
    if (decision.matched_rule >= 0) {
        const auto index = static_cast<std::size_t>(decision.matched_rule);
        const auto* name = purplex_rules_policy_rule_name(policy.policy.get(), index);
        const auto* json = purplex_rules_policy_rule_json(policy.policy.get(), index);
        if (name != nullptr) { event.matched_rule_name = name; }
        if (json != nullptr) { event.matched_rule_json = json; }
    }
    if (decision.exempted_rule >= 0) {
        event.exempted_rule_index = decision.exempted_rule;
        const auto* name = purplex_rules_policy_rule_name(policy.policy.get(), static_cast<std::size_t>(decision.exempted_rule));
        if (name != nullptr) { event.exempted_rule_name = name; }
    }
}
} // namespace purplex_ldap
