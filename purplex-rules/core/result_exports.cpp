// 결과 접근자. NULL 결과와 범위를 벗어난 숫자는 중립 값을 준다(AGT-001 BR-7, RULE-001 BR-65).
#include <cstddef>
#include <cstdint>

#include "export_fence.h"
#include "purplex_rules.h"
#include "rules_result.h"

namespace {

const char* text_at(const std::vector<std::string>& texts, std::size_t index) {
    return index < texts.size() ? texts[index].c_str() : nullptr;
}

} // namespace

int32_t PURPLEX_RULES_CALL purplex_rules_result_verdict(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<int32_t>(PURPLEX_RULES_VERDICT_REJECTED, [&] {
        const bool accepted = result != nullptr && result->report.accepted;
        return accepted ? PURPLEX_RULES_VERDICT_ACCEPTED : PURPLEX_RULES_VERDICT_REJECTED;
    });
}

size_t PURPLEX_RULES_CALL purplex_rules_result_error_count(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<size_t>(0, [&] {
        return result != nullptr ? result->report.errors.size() : size_t{0};
    });
}

const char* PURPLEX_RULES_CALL purplex_rules_result_error(const PurplexRulesResult* result, size_t index) {
    return purplex_rules::fenced_value<const char*>(nullptr, [&]() -> const char* {
        return result != nullptr ? text_at(result->report.errors, index) : nullptr;
    });
}

size_t PURPLEX_RULES_CALL purplex_rules_result_warning_count(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<size_t>(0, [&] {
        return result != nullptr ? result->report.warnings.size() : size_t{0};
    });
}

const char* PURPLEX_RULES_CALL purplex_rules_result_warning(const PurplexRulesResult* result, size_t index) {
    return purplex_rules::fenced_value<const char*>(nullptr, [&]() -> const char* {
        return result != nullptr ? text_at(result->report.warnings, index) : nullptr;
    });
}

int32_t PURPLEX_RULES_CALL purplex_rules_result_kind(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<int32_t>(PURPLEX_RULES_KIND_ANY, [&] {
        return result != nullptr ? result->report.kind : PURPLEX_RULES_KIND_ANY;
    });
}

const char* PURPLEX_RULES_CALL purplex_rules_result_version(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<const char*>(nullptr, [&]() -> const char* {
        if (result == nullptr || !result->report.version) {
            return nullptr;
        }
        return result->report.version->c_str();
    });
}

const char* PURPLEX_RULES_CALL purplex_rules_result_updated_at(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<const char*>(nullptr, [&]() -> const char* {
        if (result == nullptr || !result->report.updated_at) {
            return nullptr;
        }
        return result->report.updated_at->c_str();
    });
}

size_t PURPLEX_RULES_CALL purplex_rules_result_rule_count(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<size_t>(0, [&] {
        return result != nullptr ? result->report.rule_count : size_t{0};
    });
}

size_t PURPLEX_RULES_CALL purplex_rules_result_lookup_count(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<size_t>(0, [&] {
        return result != nullptr ? result->report.lookups.size() : size_t{0};
    });
}

const char* PURPLEX_RULES_CALL
purplex_rules_result_lookup_name(const PurplexRulesResult* result, size_t index) {
    return purplex_rules::fenced_value<const char*>(nullptr, [&]() -> const char* {
        if (result == nullptr || index >= result->report.lookups.size()) {
            return nullptr;
        }
        return result->report.lookups[index].value.c_str();
    });
}

int32_t PURPLEX_RULES_CALL purplex_rules_result_lookup_kind(const PurplexRulesResult* result, size_t index) {
    return purplex_rules::fenced_value<int32_t>(0, [&] {
        if (result == nullptr || index >= result->report.lookups.size()) {
            return int32_t{0};
        }
        return result->report.lookups[index].kind;
    });
}

const uint8_t* PURPLEX_RULES_CALL purplex_rules_result_canonical_bytes(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<const uint8_t*>(nullptr, [&]() -> const uint8_t* {
        if (result == nullptr || !result->report.has_canonical) {
            return nullptr;
        }
        return reinterpret_cast<const uint8_t*>(result->report.canonical.data());
    });
}

size_t PURPLEX_RULES_CALL purplex_rules_result_canonical_length(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<size_t>(0, [&] {
        return result != nullptr && result->report.has_canonical ? result->report.canonical.size()
                                                                 : size_t{0};
    });
}

uint64_t PURPLEX_RULES_CALL purplex_rules_result_hash(const PurplexRulesResult* result) {
    return purplex_rules::fenced_value<uint64_t>(0, [&] {
        // 컴파일 결과는 바이트 없이 해시만 갖고 검증 결과는 해시가 없다(RULE-002 BR-2).
        return result != nullptr ? result->report.hash : uint64_t{0};
    });
}
