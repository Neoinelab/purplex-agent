#include <cstddef>
#include <cstdint>
#include <memory>
#include <span>

#include "document_check.h"
#include "export_fence.h"
#include "purplex_rules.h"

// 불투명 결과 개체의 실제 모양. 전역 가변 상태는 두지 않습니다.
struct PurplexRulesResult {
    purplex_rules::DocumentVerdict verdict;
};

namespace {

constexpr std::uint32_t kAbiVersion = 1;

bool is_valid_call(const PurplexRulesInput* input, PurplexRulesResult** result) {
    if (input == nullptr || result == nullptr) {
        return false;
    }
    if (input->bytes == nullptr && input->length > 0) {
        return false;
    }
    return input->expected_kind >= PURPLEX_RULES_KIND_ANY &&
           input->expected_kind <= PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET;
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
    if (!is_valid_call(input, result)) {
        return PURPLEX_RULES_INVALID_ARGUMENT;
    }
    return purplex_rules::fenced_status([&] {
        const std::span<const std::uint8_t> document(input->bytes, input->length);
        // 해제는 호출자가 purplex_rules_result_free 로 합니다. 그때까지 예외가 나도 여기서 정리됩니다.
        auto owned = std::make_unique<PurplexRulesResult>();
        owned->verdict = purplex_rules::check_document(document);
        *result = owned.release();
    });
}

int32_t PURPLEX_RULES_CALL purplex_rules_result_verdict(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<int32_t>(PURPLEX_RULES_VERDICT_REJECTED, [&] {
        const bool accepted = result != nullptr && result->verdict.accepted;
        return accepted ? PURPLEX_RULES_VERDICT_ACCEPTED : PURPLEX_RULES_VERDICT_REJECTED;
    });
}

size_t PURPLEX_RULES_CALL purplex_rules_result_error_count(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<size_t>(0, [&] {
        return result != nullptr ? result->verdict.errors.size() : size_t{0};
    });
}

const char* PURPLEX_RULES_CALL purplex_rules_result_error(const PurplexRulesResult* result, size_t index) {
    return purplex_rules::fenced_value<const char*>(nullptr, [&]() -> const char* {
        if (result == nullptr || index >= result->verdict.errors.size()) {
            return nullptr;
        }
        return result->verdict.errors[index].c_str();
    });
}

void PURPLEX_RULES_CALL purplex_rules_result_free(PurplexRulesResult* result) {
    purplex_rules::fenced_status([&] { const std::unique_ptr<PurplexRulesResult> reclaimed(result); });
}
