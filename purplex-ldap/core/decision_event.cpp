#include "decision_event.h"

#include <cstddef>

namespace purplex_ldap {
namespace {
void put_rule_name(std::string& target, const PolicyDocument& policy, std::int64_t index) {
    const auto* name = purplex_rules_policy_rule_name(policy.policy.get(), static_cast<std::size_t>(index));
    if (name != nullptr) {
        target = name;
    }
}
} // namespace

void fill_event_from_decision(
        RequestEvent& event, const PolicyDocument& policy, const PurplexRulesDecision& decision
) {
    event.ruleset_hash = policy.hash;
    event.action = decision.action == PURPLEX_RULES_ACTION_BLOCK ? "Blocked" : "Allowed";
    event.overrode = decision.overrode != 0;
    if (decision.matched_rule >= 0) {
        put_rule_name(event.matched_rule_name, policy, decision.matched_rule);
    }
    if (decision.exempted_rule >= 0) {
        event.exempted_rule_index = decision.exempted_rule;
        put_rule_name(event.exempted_rule_name, policy, decision.exempted_rule);
    }
}

} // namespace purplex_ldap
