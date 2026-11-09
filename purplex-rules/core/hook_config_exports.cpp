// LDAP-001 4.2 내보내기: 후킹 설정 문서 만들기, 해석, 조회.
// 던질 수 있는 본문은 내보내기 울타리 안에서 돈다. 조회는 NULL 개체에 NULL이나 0을 준다.
#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>
#include <utility>

#include "export_fence.h"
#include "hook_config.h"
#include "purplex_rules.h"
#include "rules_result.h"

namespace {

bool is_build_call(const PurplexRulesHookConfigInput* input, PurplexRulesResult** result) {
    if (input == nullptr || result == nullptr) {
        return false;
    }
    if (input->log_path == nullptr || input->offsets == nullptr) {
        return false;
    }
    return input->rule_set_bytes != nullptr || input->rule_set_length == 0;
}

bool is_parse_call(
        const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesHookConfig** config
) {
    if (input == nullptr || result == nullptr || config == nullptr) {
        return false;
    }
    if (input->bytes == nullptr && input->length > 0) {
        return false;
    }
    return input->expected_kind == PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG;
}

} // namespace

int32_t PURPLEX_RULES_CALL
purplex_rules_hook_config_build(const PurplexRulesHookConfigInput* input, PurplexRulesResult** result) {
    if (result != nullptr) {
        *result = nullptr;
    }
    if (!is_build_call(input, result)) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    return purplex_rules::fenced_status([&] {
        auto owned = std::make_unique<PurplexRulesResult>();
        owned->report = purplex_rules::build_hook_config(
                purplex_rules::HookConfigRequest{
                        std::span<const std::uint8_t>(input->rule_set_bytes, input->rule_set_length),
                        input->log_path,
                        *input->offsets
                }
        );
        *result = owned.release();
    });
}

int32_t PURPLEX_RULES_CALL purplex_rules_hook_config_parse(
        const PurplexRulesInput* input, PurplexRulesResult** result, PurplexRulesHookConfig** config
) {
    if (result != nullptr) {
        *result = nullptr;
    }
    if (config != nullptr) {
        *config = nullptr;
    }
    if (!is_parse_call(input, result, config)) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    return purplex_rules::fenced_status([&] {
        purplex_rules::ParsedHookConfig parsed =
                purplex_rules::parse_hook_config(std::span<const std::uint8_t>(input->bytes, input->length));
        auto owned = std::make_unique<PurplexRulesResult>();
        owned->report = std::move(parsed.report);
        // 던질 수 있는 모든 것이 끝난 뒤에만 함께 내준다.
        *result = owned.release();
        *config = parsed.config.release();
    });
}

void PURPLEX_RULES_CALL purplex_rules_hook_config_free(PurplexRulesHookConfig* config) {
    purplex_rules::fenced_status([&] { const std::unique_ptr<PurplexRulesHookConfig> reclaimed(config); });
}

const PurplexRulesHookOffsets* PURPLEX_RULES_CALL
purplex_rules_hook_config_offsets(const PurplexRulesHookConfig* config) {
    return config != nullptr ? &config->offsets : nullptr;
}

const char* PURPLEX_RULES_CALL purplex_rules_hook_config_log_path(const PurplexRulesHookConfig* config) {
    return config != nullptr ? config->log_path.c_str() : nullptr;
}

const uint8_t* PURPLEX_RULES_CALL
purplex_rules_hook_config_rule_set_bytes(const PurplexRulesHookConfig* config) {
    return config != nullptr ? reinterpret_cast<const uint8_t*>(config->rule_set.data()) : nullptr;
}

size_t PURPLEX_RULES_CALL purplex_rules_hook_config_rule_set_length(const PurplexRulesHookConfig* config) {
    return config != nullptr ? config->rule_set.size() : 0;
}
