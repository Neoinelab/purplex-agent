#pragma once
#include "purplex_rules.h"
#include <memory>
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
};

struct PolicyRead {
    std::unique_ptr<PolicyDocument> document;
    std::string reason;
};

PolicyRead read_policy_document(std::span<const std::uint8_t> bytes);

} // namespace purplex_ldap
