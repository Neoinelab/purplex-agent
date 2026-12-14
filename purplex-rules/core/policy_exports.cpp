// RULE-002 4.1 내보내기: 정규화 문서를 정책으로 컴파일, 읽기, 결정.
// 던질 수 있는 본문은 내보내기 울타리 안에서 돈다(AGT-001 4.1). 조회는 NULL 정책에 0이나 NULL을 준다.
#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>
#include <string_view>

#include "document_reread.h"
#include "export_fence.h"
#include "policy_compile.h"
#include "policy_evaluate.h"
#include "purplex_rules.h"
#include "rules_result.h"

namespace {

bool is_compile_call(const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesPolicy** policy) {
    if (input == nullptr || result == nullptr || policy == nullptr) {
        return false;
    }
    if (input->bytes == nullptr && input->length > 0) {
        return false;
    }
    // Q16: 여기서는 LdapRuleSet과 RpcRuleSet만 결정한다.
    return input->expected_kind == PURPLEX_RULES_KIND_LDAP_RULE_SET ||
           input->expected_kind == PURPLEX_RULES_KIND_RPC_RULE_SET;
}

const purplex_rules::RuleFacts* fact_at(const PurplexRulesPolicy* policy, std::size_t index) {
    if (policy == nullptr || index >= policy->rules.rules.size()) {
        return nullptr;
    }
    return &policy->rules.rules[index];
}

} // namespace

int32_t PURPLEX_RULES_CALL purplex_rules_policy_compile(
        const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesPolicy** policy
) {
    if (result != nullptr) {
        *result = nullptr;
    }
    if (policy != nullptr) {
        *policy = nullptr;
    }
    if (!is_compile_call(input, result, policy)) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    return purplex_rules::fenced_status([&] {
        const std::span<const std::uint8_t> bytes(input->bytes, input->length);
        purplex_rules::RereadDocument reread = purplex_rules::reread_keeping_model(bytes, input->expected_kind);
        std::unique_ptr<PurplexRulesPolicy> compiled;
        if (reread.verdict.applicable) {
            const std::string_view canonical(reinterpret_cast<const char*>(bytes.data()), bytes.size());
            compiled = purplex_rules::compile_policy(
                    purplex_rules::PolicySource{reread.normalized.document, canonical}
            );
        }
        auto owned = std::make_unique<PurplexRulesResult>();
        owned->report = std::move(reread.normalized.report);
        // 던질 수 있는 모든 것이 끝난 뒤에만 함께 내준다.
        *result = owned.release();
        *policy = compiled.release();
    });
}

void PURPLEX_RULES_CALL purplex_rules_policy_free(PurplexRulesPolicy* policy) {
    purplex_rules::fenced_status([&] { const std::unique_ptr<PurplexRulesPolicy> reclaimed(policy); });
}

uint64_t PURPLEX_RULES_CALL purplex_rules_policy_hash(const PurplexRulesPolicy* policy) {
    return policy != nullptr ? policy->rules.hash : 0;
}

size_t PURPLEX_RULES_CALL purplex_rules_policy_rule_count(const PurplexRulesPolicy* policy) {
    return policy != nullptr ? policy->rules.rules.size() : 0;
}

int32_t PURPLEX_RULES_CALL purplex_rules_policy_kind(const PurplexRulesPolicy* policy) {
    return policy != nullptr ? policy->rules.kind : PURPLEX_RULES_KIND_ANY;
}

int32_t PURPLEX_RULES_CALL purplex_rules_policy_debug(const PurplexRulesPolicy* policy) {
    return policy != nullptr && policy->rules.debug ? 1 : 0;
}

// 숫자 여섯 개를 옮길 뿐이라 던질 것이 없어 울타리를 두지 않는다(LDAP-008 BR-16).
int32_t PURPLEX_RULES_CALL purplex_rules_policy_ldap_input_limits(
        const PurplexRulesPolicy* policy, PurplexRulesLdapInputLimits* out
) {
    if (policy == nullptr || out == nullptr || policy->rules.kind != PURPLEX_RULES_KIND_LDAP_RULE_SET) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    const purplex_rules::InputLimitValues& values = policy->rules.input_limits;
    *out = PurplexRulesLdapInputLimits{values[0], values[1], values[2], values[3], values[4], values[5]};
    return PURPLEX_RULES_OK;
}

const char* PURPLEX_RULES_CALL purplex_rules_policy_rule_name(const PurplexRulesPolicy* policy, size_t index) {
    const purplex_rules::RuleFacts* fact = fact_at(policy, index);
    return fact != nullptr ? fact->name.c_str() : nullptr;
}

int32_t PURPLEX_RULES_CALL purplex_rules_policy_rule_verbose(const PurplexRulesPolicy* policy, size_t index) {
    const purplex_rules::RuleFacts* fact = fact_at(policy, index);
    return fact != nullptr && fact->verbose ? 1 : 0;
}

int32_t PURPLEX_RULES_CALL purplex_rules_evaluate_ldap(
        const PurplexRulesPolicy* policy,
        const PurplexRulesLdapRequest* request,
        PurplexRulesDecision* decision
) {
    return purplex_rules::evaluate_ldap(policy, request, decision);
}

int32_t PURPLEX_RULES_CALL purplex_rules_evaluate_rpc(
        const PurplexRulesPolicy* policy, const PurplexRulesRpcCall* call, PurplexRulesDecision* decision
) {
    return purplex_rules::evaluate_rpc(policy, call, decision);
}
