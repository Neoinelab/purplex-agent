#include "policy_document.h"

namespace purplex_ldap {
namespace {
std::string rejection(const RulesResult& result) {
    const char* error = purplex_rules_result_error(result.get(), 0);
    return error == nullptr ? "규칙 문서를 적용하지 못했습니다" : error;
}
} // namespace

PolicyRead read_policy_document(std::span<const std::uint8_t> bytes) {
    auto document = std::make_unique<PolicyDocument>();
    PurplexRulesResult* raw_result = nullptr;
    PurplexRulesHookConfig* raw_config = nullptr;
    const PurplexRulesInput input{bytes.data(), bytes.size(), PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG};
    const auto status = purplex_rules_hook_config_parse(&input, &raw_result, &raw_config);
    RulesResult result(raw_result);
    document->config.reset(raw_config);
    if (status != 0 || raw_config == nullptr) { return {nullptr, rejection(result)}; }
    const PurplexRulesInput rules{
        purplex_rules_hook_config_rule_set_bytes(raw_config),
        purplex_rules_hook_config_rule_set_length(raw_config), PURPLEX_RULES_KIND_LDAP_RULE_SET};
    // 지금 받지 않는 규칙이 든 문서는 적용하지 않고 이전 정책을 둔다(PRD FR-RULE-07·08).
    raw_result = nullptr;
    const auto checked = purplex_rules_check_enforceable(&rules, &raw_result);
    result.reset(raw_result);
    if (checked != 0 || purplex_rules_result_verdict(result.get()) != 1) { return {nullptr, rejection(result)}; }
    PurplexRulesPolicy* raw_policy = nullptr;
    raw_result = nullptr;
    const auto compiled = purplex_rules_policy_compile(&rules, &raw_result, &raw_policy);
    result.reset(raw_result);
    document->policy.reset(raw_policy);
    if (compiled != 0 || raw_policy == nullptr) { return {nullptr, rejection(result)}; }
    document->hash = purplex_rules_policy_hash(raw_policy);
    document->rule_count = static_cast<std::uint32_t>(purplex_rules_policy_rule_count(raw_policy));
    document->debug = purplex_rules_policy_debug(raw_policy) != 0;
    if (purplex_rules_policy_ldap_input_limits(raw_policy, &document->input_limits) != 0) {
        return {nullptr, "규칙 문서의 입력 상한을 읽지 못했습니다"};
    }
    return {std::move(document), {}};
}
} // namespace purplex_ldap
