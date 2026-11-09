// LDAP-001용 테스트 지원: 후킹 설정 문서 ABI를 부르고 호출 쪽에서 보이는 값을 모두 기록한다.
// 그래서 각 테스트는 호출 순서가 아니라 결과를 비교한다.
#pragma once

#include <array>
#include <cstddef>
#include <cstdint>
#include <string>
#include <vector>

#include "purplex_rules.h"
#include "rule_text.h"
#include "rules_call.h"

namespace rules_test {

inline constexpr std::size_t kHookOffsetCount = 16;

// BR-19의 키 순서대로 구조체의 16개 값을 꺼냅니다. 필드 이름이 순서의 기준입니다.
inline std::array<std::uint32_t, kHookOffsetCount> offsets_as_array(const PurplexRulesHookOffsets& offsets) {
    return {offsets.add_request,
            offsets.del_request,
            offsets.modify_request,
            offsets.modify_dn_request,
            offsets.compare_request,
            offsets.search_request,
            offsets.search_request_version,
            offsets.extended_request,
            offsets.extended_request_version,
            offsets.init,
            offsets.cleanup,
            offsets.set_security_context_atts,
            offsets.get_user_name_a,
            offsets.get_user_sid_from_current_token,
            offsets.impersonate_any_client,
            offsets.un_impersonate_any_client};
}

inline PurplexRulesHookOffsets offsets_from_array(const std::array<std::uint32_t, kHookOffsetCount>& values) {
    return PurplexRulesHookOffsets{
            values[0],
            values[1],
            values[2],
            values[3],
            values[4],
            values[5],
            values[6],
            values[7],
            values[8],
            values[9],
            values[10],
            values[11],
            values[12],
            values[13],
            values[14],
            values[15]
    };
}

// contracts/hook-config/offsets.tsv: 줄마다 "<키><TAB><값>"이고 줄 순서가 BR-19의 키 순서입니다.
inline std::array<std::uint32_t, kHookOffsetCount> fixture_offset_values() {
    std::array<std::uint32_t, kHookOffsetCount> values{};
    std::size_t index = 0;
    for (const std::string& line : fixture_lines("hook-config/offsets.tsv")) {
        if (index < kHookOffsetCount) {
            values[index++] = static_cast<std::uint32_t>(std::stoul(line.substr(line.find('\t') + 1)));
        }
    }
    return values;
}

inline std::string hook_fixture(const std::string& relative_path) {
    return contract_samples::read_text("hook-config/" + relative_path);
}

// 만들기 호출 한 번에서 보이는 값.
struct HookBuild {
    std::int32_t status = 0;
    bool has_result = false;
    std::int32_t verdict = -1;
    std::vector<std::string> errors;
    std::int32_t kind = -1;
    std::string document;
    std::uint64_t hash = 0;
};

inline HookBuild build_hook_config(
        const std::string& rule_set, const std::string& log_path, const PurplexRulesHookOffsets& offsets
) {
    const PurplexRulesHookConfigInput input{
            reinterpret_cast<const std::uint8_t*>(rule_set.data()),
            rule_set.size(),
            log_path.c_str(),
            &offsets
    };
    OwnedResult owned;
    HookBuild seen;
    seen.status = purplex_rules_hook_config_build(&input, owned.out());
    if (owned.get() == nullptr) {
        return seen;
    }
    seen.has_result = true;
    seen.verdict = purplex_rules_result_verdict(owned.get());
    seen.errors = collect_texts(
            purplex_rules_result_error_count(owned.get()), &purplex_rules_result_error, owned.get()
    );
    seen.kind = purplex_rules_result_kind(owned.get());
    const std::uint8_t* bytes = purplex_rules_result_canonical_bytes(owned.get());
    if (bytes != nullptr) {
        seen.document.assign(
                reinterpret_cast<const char*>(bytes), purplex_rules_result_canonical_length(owned.get())
        );
    }
    seen.hash = purplex_rules_result_hash(owned.get());
    return seen;
}

// 해석 호출 한 번에서 보이는 값. config가 NULL이 아니면 조회 함수가 돌려준 값을 복사해 둡니다.
struct HookParse {
    std::int32_t status = 0;
    bool has_result = false;
    std::int32_t verdict = -1;
    std::vector<std::string> errors;
    bool has_config = false;
    std::array<std::uint32_t, kHookOffsetCount> offsets{};
    std::string log_path;
    std::string rule_set;
};

inline HookParse parse_hook_config(const std::string& document) {
    const PurplexRulesInput input{
            reinterpret_cast<const std::uint8_t*>(document.data()),
            document.size(),
            PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG
    };
    OwnedResult owned;
    PurplexRulesHookConfig* config = reinterpret_cast<PurplexRulesHookConfig*>(std::uintptr_t{1});
    HookParse seen;
    seen.status = purplex_rules_hook_config_parse(&input, owned.out(), &config);
    if (owned.get() != nullptr) {
        seen.has_result = true;
        seen.verdict = purplex_rules_result_verdict(owned.get());
        seen.errors = collect_texts(
                purplex_rules_result_error_count(owned.get()), &purplex_rules_result_error, owned.get()
        );
    }
    seen.has_config = config != nullptr;
    // 거부인데 config가 NULL이 아니면 값을 읽지 않고 테스트가 그 사실로 실패하게 둔다.
    if (config != nullptr && seen.verdict == PURPLEX_RULES_VERDICT_ACCEPTED) {
        seen.offsets = offsets_as_array(*purplex_rules_hook_config_offsets(config));
        seen.log_path = purplex_rules_hook_config_log_path(config);
        const std::uint8_t* rule_set = purplex_rules_hook_config_rule_set_bytes(config);
        seen.rule_set.assign(
                reinterpret_cast<const char*>(rule_set), purplex_rules_hook_config_rule_set_length(config)
        );
        purplex_rules_hook_config_free(config);
    }
    return seen;
}

inline std::string joined_lines(const std::vector<std::string>& lines) {
    std::string text;
    for (std::size_t index = 0; index < lines.size(); ++index) {
        text += (index == 0 ? "" : "\n") + lines[index];
    }
    return text;
}

} // namespace rules_test
