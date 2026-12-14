#include "rpc_policy.h"

namespace purplex_rpc {

namespace {

struct ResultRelease {
    void operator()(PurplexRulesResult* result) const {
        purplex_rules_result_free(result);
    }
};

std::string first_error_of(const PurplexRulesResult* result) {
    if (result == nullptr || purplex_rules_result_error_count(result) == 0) {
        return {};
    }
    const char* text = purplex_rules_result_error(result, 0);
    return text == nullptr ? std::string() : std::string(text);
}

} // namespace

std::string RpcPolicy::enforcement_error(std::span<const std::uint8_t> document) {
    const PurplexRulesInput input{document.data(), document.size(), PURPLEX_RULES_KIND_RPC_RULE_SET};
    PurplexRulesResult* raw_result = nullptr;
    const std::int32_t status = purplex_rules_check_enforceable(&input, &raw_result);
    const std::unique_ptr<PurplexRulesResult, ResultRelease> result(raw_result);
    if (status == PURPLEX_RULES_OK && purplex_rules_result_verdict(result.get()) == 1) {
        return {};
    }
    const std::string first = first_error_of(result.get());
    return first.empty() ? std::string("규칙 문서를 적용하지 못했습니다") : first;
}

std::unique_ptr<RpcPolicy>
RpcPolicy::compile(std::span<const std::uint8_t> document, std::string& first_error) {
    const PurplexRulesInput input{document.data(), document.size(), PURPLEX_RULES_KIND_RPC_RULE_SET};
    PurplexRulesResult* raw_result = nullptr;
    PurplexRulesPolicy* raw_policy = nullptr;
    const std::int32_t status = purplex_rules_policy_compile(&input, &raw_result, &raw_policy);
    const std::unique_ptr<PurplexRulesResult, ResultRelease> result(raw_result);
    std::unique_ptr<PurplexRulesPolicy, PolicyRelease> policy(raw_policy);
    if (status != PURPLEX_RULES_OK || policy == nullptr) {
        first_error = first_error_of(result.get());
        return nullptr;
    }
    first_error.clear();
    return std::make_unique<RpcPolicy>(Key{}, policy.release());
}

RpcPolicy::RpcPolicy(Key, PurplexRulesPolicy* handle) :
    handle_(handle),
    hash_(purplex_rules_policy_hash(handle)),
    rule_count_(purplex_rules_policy_rule_count(handle)) {}

RpcPolicy::~RpcPolicy() = default;

std::string_view RpcPolicy::rule_name(std::int32_t index) const {
    if (index < 0) {
        return {};
    }
    const char* name = purplex_rules_policy_rule_name(handle_.get(), static_cast<std::size_t>(index));
    return name == nullptr ? std::string_view() : std::string_view(name);
}

bool RpcPolicy::rule_verbose(std::int32_t index) const {
    return index >= 0 &&
           purplex_rules_policy_rule_verbose(handle_.get(), static_cast<std::size_t>(index)) != 0;
}

} // namespace purplex_rpc
