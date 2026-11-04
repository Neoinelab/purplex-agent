// RULE-001용 테스트 지원: 내보낸 C ABI로 validate/normalize를 돌리고 호출 쪽이 볼 수 있는 모든 것을 기록한다.
// 그래서 각 테스트는 호출 순서가 아니라 결과를 비교한다.
#pragma once

#include <cstddef>
#include <cstdint>
#include <iostream>
#include <string>
#include <vector>

#include "contract_samples.h"
#include "native_test.h"
#include "rules_call.h"

namespace rules_test {

inline constexpr std::int64_t kContextUpdatedAt = 1793750400;

struct SidPair {
    std::string name;
    std::string sid;
};

// normalize 호출의 입력 중 문서 자체가 아닌 것.
struct NormalizeContext {
    std::int64_t default_updated_at = kContextUpdatedAt;
    std::vector<SidPair> sids;
};

struct Lookup {
    std::int32_t kind = 0;
    std::string value;
};

// 호출 하나에서 조회 함수가 드러내는 모든 값. 바이트는 std::string으로 둔다(이진 안전).
struct Outcome {
    std::int32_t status = 0;
    bool has_result = false;
    std::int32_t verdict = -1;
    std::vector<std::string> errors;
    std::vector<std::string> warnings;
    std::int32_t kind = -1;
    bool has_version = false;
    std::string version;
    std::size_t rule_count = 0;
    std::vector<Lookup> lookups;
    bool has_canonical = false;
    std::string canonical;
    std::uint64_t hash = 0;
};

inline std::vector<std::string> collect_texts(
        std::size_t count,
        const char* (*at)(const PurplexRulesResult*, std::size_t),
        const PurplexRulesResult* result
) {
    std::vector<std::string> texts;
    for (std::size_t index = 0; index < count; ++index) {
        const char* text = at(result, index);
        texts.push_back(text != nullptr ? text : "<null>");
    }
    return texts;
}

inline std::vector<Lookup> collect_lookups(const PurplexRulesResult* result) {
    std::vector<Lookup> lookups;
    const std::size_t count = purplex_rules_result_lookup_count(result);
    for (std::size_t index = 0; index < count; ++index) {
        const char* name = purplex_rules_result_lookup_name(result, index);
        lookups.push_back(
                Lookup{purplex_rules_result_lookup_kind(result, index), name != nullptr ? name : "<null>"}
        );
    }
    return lookups;
}

inline Outcome observe(std::int32_t status, const PurplexRulesResult* result) {
    Outcome seen;
    seen.status = status;
    if (result == nullptr) {
        return seen;
    }
    seen.has_result = true;
    seen.verdict = purplex_rules_result_verdict(result);
    seen.errors =
            collect_texts(purplex_rules_result_error_count(result), &purplex_rules_result_error, result);
    seen.warnings =
            collect_texts(purplex_rules_result_warning_count(result), &purplex_rules_result_warning, result);
    seen.kind = purplex_rules_result_kind(result);
    const char* version = purplex_rules_result_version(result);
    seen.has_version = version != nullptr;
    if (version != nullptr) {
        seen.version = version;
    }
    seen.rule_count = purplex_rules_result_rule_count(result);
    seen.lookups = collect_lookups(result);
    const std::uint8_t* bytes = purplex_rules_result_canonical_bytes(result);
    seen.has_canonical = bytes != nullptr;
    if (bytes != nullptr) {
        seen.canonical.assign(
                reinterpret_cast<const char*>(bytes), purplex_rules_result_canonical_length(result)
        );
    }
    seen.hash = purplex_rules_result_hash(result);
    return seen;
}

inline PurplexRulesInput as_input(const std::string& text, std::int32_t expected_kind) {
    return PurplexRulesInput{reinterpret_cast<const std::uint8_t*>(text.data()), text.size(), expected_kind};
}

inline Outcome run_validate(const std::string& text, std::int32_t expected_kind = PURPLEX_RULES_KIND_ANY) {
    const PurplexRulesInput input = as_input(text, expected_kind);
    OwnedResult owned;
    const std::int32_t status = purplex_rules_validate(&input, owned.out());
    return observe(status, owned.get());
}

inline Outcome run_normalize(
        const std::string& text,
        const NormalizeContext& context,
        std::int32_t expected_kind = PURPLEX_RULES_KIND_ANY
) {
    std::vector<PurplexRulesSidEntry> entries;
    for (const SidPair& pair : context.sids) {
        entries.push_back(PurplexRulesSidEntry{pair.name.c_str(), pair.sid.c_str()});
    }
    const PurplexRulesNormalizeInput input{
            as_input(text, expected_kind),
            context.default_updated_at,
            entries.empty() ? nullptr : entries.data(),
            entries.size()
    };
    OwnedResult owned;
    const std::int32_t status = purplex_rules_normalize(&input, owned.out());
    return observe(status, owned.get());
}

inline std::vector<std::string> split_on(const std::string& text, char separator) {
    std::vector<std::string> parts;
    std::size_t from = 0;
    while (true) {
        const std::size_t at = text.find(separator, from);
        if (at == std::string::npos) {
            parts.push_back(text.substr(from));
            return parts;
        }
        parts.push_back(text.substr(from, at - from));
        from = at + 1;
    }
}

// contracts/ 텍스트 파일의 비어 있지 않은 줄. 빈 파일에는 줄이 없다.
inline std::vector<std::string> fixture_lines(const std::string& relative_path) {
    const std::string text = contract_samples::read_text(relative_path);
    return text.empty() ? std::vector<std::string>{} : split_on(text, '\n');
}

// contracts/rules/normalize-context.tsv를 읽는다: 첫 줄은 "updatedAt<TAB><unix seconds>", 이어서 "sid<TAB>name<TAB>sid".
inline NormalizeContext standard_context() {
    NormalizeContext context;
    for (const std::string& line : fixture_lines("rules/normalize-context.tsv")) {
        const std::vector<std::string> cells = split_on(line, '\t');
        if (cells.size() == 2 && cells[0] == "updatedAt") {
            context.default_updated_at = std::stoll(cells[1]);
        } else if (cells.size() == 3 && cells[0] == "sid") {
            context.sids.push_back(SidPair{cells[1], cells[2]});
        }
    }
    return context;
}

} // namespace rules_test
