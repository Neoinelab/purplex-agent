#pragma once
#include "input_limit.h"
#include "purplex_rules.h"
#include <cstdint>
#include <memory>
#include <optional>
#include <span>
#include <string>

namespace purplex_ldap {

struct PolicyDeleter { void operator()(PurplexRulesPolicy* value) const { purplex_rules_policy_free(value); } };
struct ConfigDeleter { void operator()(PurplexRulesHookConfig* value) const { purplex_rules_hook_config_free(value); } };
struct ResultDeleter { void operator()(PurplexRulesResult* value) const { purplex_rules_result_free(value); } };
using RulesResult = std::unique_ptr<PurplexRulesResult, ResultDeleter>;

struct PolicyDocument {
    std::unique_ptr<PurplexRulesPolicy, PolicyDeleter> policy;
    std::unique_ptr<PurplexRulesHookConfig, ConfigDeleter> config;
    std::uint64_t hash = 0;
    std::uint32_t rule_count = 0;
    bool debug = false;
    // 상한은 규칙과 한 묶음이라 정책을 바꾸면 함께 바뀐다(LDAP-008 BR-19, BR-20).
    PurplexRulesLdapInputLimits input_limits = kDefaultInputLimits;
};

// 요청 하나가 처음부터 끝까지 쓰는 정책의 몫이다: 읽기 상한과 상한 초과 이벤트의 RulesetHash(LDAP-008 BR-21).
struct AppliedPolicy {
    PurplexRulesLdapInputLimits limits = kDefaultInputLimits;
    std::optional<std::uint64_t> hash;
};

inline AppliedPolicy applied_policy(const PolicyDocument& document) {
    return AppliedPolicy{document.input_limits, document.hash};
}

struct PolicyRead {
    std::unique_ptr<PolicyDocument> document;
    std::string reason;
};

PolicyRead read_policy_document(std::span<const std::uint8_t> bytes);

} // namespace purplex_ldap
