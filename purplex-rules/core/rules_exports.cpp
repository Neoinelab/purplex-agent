#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>
#include <string>

#include "document_limits.h"
#include "export_fence.h"
#include "purplex_rules.h"
#include "rules_result.h"
#include "value_formats.h"

namespace {

constexpr std::uint32_t kAbiVersion = 1;

bool is_valid_document(const PurplexRulesInput& input) {
    if (input.bytes == nullptr && input.length > 0) {
        return false;
    }
    return input.expected_kind >= PURPLEX_RULES_KIND_ANY &&
           input.expected_kind <= PURPLEX_RULES_KIND_RPC_RULE_SET;
}

std::span<const std::uint8_t> document_bytes(const PurplexRulesInput& input) {
    return std::span<const std::uint8_t>(input.bytes, input.length);
}

// BR-66: 표의 모든 문제는 인자 오류다. 이름은 바이트 단위로 비교한다.
bool fill_sid_table(const PurplexRulesNormalizeInput& input, purplex_rules::NormalizeContext& context) {
    if (input.sid_entry_count > 0 && input.sid_entries == nullptr) {
        return false;
    }
    for (std::size_t index = 0; index < input.sid_entry_count; ++index) {
        const PurplexRulesSidEntry& entry = input.sid_entries[index];
        if (entry.name == nullptr || entry.sid == nullptr) {
            return false;
        }
        std::optional<std::string> sid = purplex_rules::canonical_sid(entry.sid);
        if (!sid || !context.sids.emplace(entry.name, std::move(*sid)).second) {
            return false;
        }
    }
    return true;
}

bool is_valid_normalize_call(const PurplexRulesNormalizeInput* input, PurplexRulesResult** result) {
    return input != nullptr && result != nullptr && is_valid_document(input->document) &&
           input->default_updated_at >= purplex_rules::kEarliestUnixSeconds &&
           input->default_updated_at <= purplex_rules::kLatestUnixSeconds;
}

} // namespace

uint32_t PURPLEX_RULES_CALL purplex_rules_abi_version(void) {
    return kAbiVersion;
}

int32_t PURPLEX_RULES_CALL
purplex_rules_validate(const PurplexRulesInput* input, PurplexRulesResult** result) {
    if (result != nullptr) {
        *result = nullptr;
    }
    if (input == nullptr || result == nullptr || !is_valid_document(*input)) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    return purplex_rules::fenced_status([&] {
        // 내줄 때까지 소유하므로 도중에 예외가 나도 남는 것이 없다.
        auto owned = std::make_unique<PurplexRulesResult>();
        owned->report = purplex_rules::validate_document(document_bytes(*input), input->expected_kind);
        *result = owned.release();
    });
}

int32_t PURPLEX_RULES_CALL
purplex_rules_check_enforceable(const PurplexRulesInput* input, PurplexRulesResult** result) {
    if (result != nullptr) {
        *result = nullptr;
    }
    if (input == nullptr || result == nullptr || !is_valid_document(*input)) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    return purplex_rules::fenced_status([&] {
        auto owned = std::make_unique<PurplexRulesResult>();
        owned->report = purplex_rules::check_enforceable_document(document_bytes(*input), input->expected_kind);
        *result = owned.release();
    });
}

int32_t PURPLEX_RULES_CALL
purplex_rules_normalize(const PurplexRulesNormalizeInput* input, PurplexRulesResult** result) {
    if (result != nullptr) {
        *result = nullptr;
    }
    if (!is_valid_normalize_call(input, result)) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    int32_t status = PURPLEX_RULES_OK;
    const int32_t fence = purplex_rules::fenced_status([&] {
        purplex_rules::NormalizeContext context;
        context.default_updated_at = input->default_updated_at;
        if (!fill_sid_table(*input, context)) {
            status = PURPLEX_RULES_INVALID_ARGUMENT;
            return;
        }
        auto owned = std::make_unique<PurplexRulesResult>();
        owned->report = purplex_rules::normalize_document(
                purplex_rules::NormalizeRequest{
                        document_bytes(input->document), input->document.expected_kind, context
                }
        );
        *result = owned.release();
    });
    return fence != PURPLEX_RULES_OK ? fence : status;
}

void PURPLEX_RULES_CALL purplex_rules_result_free(PurplexRulesResult* result) {
    purplex_rules::fenced_status([&] { const std::unique_ptr<PurplexRulesResult> reclaimed(result); });
}
