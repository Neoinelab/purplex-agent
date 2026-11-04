#include "policy_evaluate.h"

#include <cstddef>

#include "export_fence.h"
#include "policy_decide.h"
#include "rule_kinds.h"

namespace purplex_rules {

namespace {

// BR-40 (Q12): 결정하지 못하면 요청을 통과시키고 감사한다. 결정 전에 실패하는 hook과
// 같은 방향이다(FR-LDAP-15 (1)).
std::int32_t undecided(PurplexRulesDecision* decision, std::int32_t status) noexcept {
    if (decision != nullptr) {
        *decision = PurplexRulesDecision{PURPLEX_RULES_ACTION_ALLOW, 1, 0, -1, -1, 0};
    }
    return status;
}

bool is_good_text(const PurplexRulesText& text) noexcept {
    return text.length == 0 || text.data != nullptr;
}

// BR-39.
bool is_good_request(const PurplexRulesLdapRequest& request) noexcept {
    if (request.operation < PURPLEX_RULES_LDAP_ADD || request.operation > PURPLEX_RULES_LDAP_EXTENDED ||
        request.scope < PURPLEX_RULES_SCOPE_NONE || request.scope > PURPLEX_RULES_SCOPE_SUBTREE) {
        return false;
    }
    for (const PurplexRulesText* text : {&request.client_address, &request.user, &request.dn, &request.filter, &request.oid}) {
        if (!is_good_text(*text)) {
            return false;
        }
    }
    if (request.attribute_count > 0 && request.attributes == nullptr) {
        return false;
    }
    for (std::size_t at = 0; at < request.attribute_count; ++at) {
        if (!is_good_text(request.attributes[at])) {
            return false;
        }
    }
    return true;
}

bool is_good_call(const PurplexRulesRpcCall& call) noexcept {
    return call.reserved == 0 && is_good_text(call.client_address) && is_good_text(call.protocol);
}

bool has_kind(const PurplexRulesPolicy* policy, std::int32_t kind) noexcept {
    return policy != nullptr && policy->rules.kind == kind;
}

} // namespace

std::int32_t evaluate_ldap(
        const PurplexRulesPolicy* policy,
        const PurplexRulesLdapRequest* request,
        PurplexRulesDecision* decision
) noexcept {
    if (decision == nullptr || request == nullptr || !has_kind(policy, kKindLdap) || !is_good_request(*request)) {
        return undecided(decision, PURPLEX_RULES_INVALID_ARGUMENT);
    }
    PurplexRulesDecision made{};
    const std::int32_t status = fenced_status([&] { made = decide_ldap(policy->rules, *request); });
    if (status != PURPLEX_RULES_OK) {
        return undecided(decision, status);
    }
    *decision = made;
    return PURPLEX_RULES_OK;
}

std::int32_t evaluate_rpc(
        const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision
) noexcept {
    if (decision == nullptr || call == nullptr || !has_kind(policy, kKindRpc) || !is_good_call(*call)) {
        return undecided(decision, PURPLEX_RULES_INVALID_ARGUMENT);
    }
    PurplexRulesDecision made{};
    const std::int32_t status = fenced_status([&] { made = decide_rpc(policy->rules, *call); });
    if (status != PURPLEX_RULES_OK) {
        return undecided(decision, status);
    }
    *decision = made;
    return PURPLEX_RULES_OK;
}

} // namespace purplex_rules
