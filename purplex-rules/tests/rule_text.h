// RULE-001용 테스트 지원: 문서 생성기, 기준 도우미, 표 주도 단언.
#pragma once

#include <cstddef>
#include <cstdint>
#include <initializer_list>
#include <iostream>
#include <string>
#include <vector>

#include "rule_probe.h"

namespace rules_test {

inline constexpr const char* kDomainSid = "S-1-5-21-1111111111-2222222222-3333333333-";

inline std::string sid_of(int rid) {
    return std::string(kDomainSid) + std::to_string(rid);
}

inline std::string wrap_document(const std::string& kind, const std::string& rules) {
    return R"({"apiVersion":"purplex/v1","kind":")" + kind + R"(","rules":[)" + rules + "]}";
}

inline std::string ldap(const std::string& rules) {
    return wrap_document("LdapRuleSet", rules);
}

inline std::string rpc(const std::string& rules) {
    return wrap_document("RpcRuleSet", rules);
}

inline std::string platform_filter(const std::string& rules) {
    return wrap_document("RpcPlatformFilterSet", rules);
}

inline std::string repeat(const std::string& piece, std::size_t count) {
    std::string text;
    text.reserve(piece.size() * count);
    for (std::size_t index = 0; index < count; ++index) {
        text += piece;
    }
    return text;
}

inline std::string joined(const std::vector<std::string>& parts) {
    std::string text;
    for (std::size_t index = 0; index < parts.size(); ++index) {
        text += (index == 0 ? "" : " / ") + parts[index];
    }
    return text;
}

// 유효한 UTF-8 글이 아닌 입력을 위해 숫자로 준 바이트.
inline std::string bytes_of(std::initializer_list<int> values) {
    std::string text;
    for (const int value : values) {
        text.push_back(static_cast<char>(value));
    }
    return text;
}

inline std::string json_escape(const std::string& text) {
    std::string escaped;
    for (const char letter : text) {
        if (letter == '\\' || letter == '"') {
            escaped.push_back('\\');
        }
        escaped.push_back(letter);
    }
    return escaped;
}

// 정규화 문서에서 "rules":[ 부터 닫는 ]} 까지의 부분.
inline std::string rules_of(const std::string& canonical) {
    const std::string marker = "\"rules\":[";
    const std::size_t at = canonical.find(marker);
    const bool closed = canonical.size() >= 2 && canonical.compare(canonical.size() - 2, 2, "]}") == 0;
    if (at == std::string::npos || !closed || at + marker.size() > canonical.size() - 2) {
        return "<no rules part>";
    }
    return canonical.substr(at + marker.size(), canonical.size() - 2 - (at + marker.size()));
}

inline std::string lookups_text(const std::vector<Lookup>& lookups) {
    std::string text;
    for (const Lookup& lookup : lookups) {
        text += (text.empty() ? "" : " | ") + std::to_string(lookup.kind) + ":" + lookup.value;
    }
    return text;
}

inline std::string shorten(const std::string& text) {
    return text.size() <= 400 ? text : text.substr(0, 400) + "...(" + std::to_string(text.size()) + " bytes)";
}

inline void fail_case(const std::string& label, const std::string& actual, const std::string& expected) {
    std::cout << "    case: " << shorten(label) << "\n      actual:   " << shorten(actual)
              << "\n      expected: " << shorten(expected) << "\n";
    purplex_test::record_check(false, purplex_test::CheckSite{"rule_text.h", 0, "case mismatch"});
}

inline void expect_equal(const std::string& label, const std::string& actual, const std::string& expected) {
    if (actual != expected) {
        fail_case(label, actual, expected);
    }
}

inline void expect_that(const std::string& label, bool condition) {
    if (!condition) {
        fail_case(label, "false", "true");
    }
}

inline std::string verdict_text(const Outcome& outcome) {
    if (outcome.status != 0 || !outcome.has_result) {
        return "call status " + std::to_string(outcome.status);
    }
    return outcome.verdict == PURPLEX_RULES_VERDICT_ACCEPTED ? "accepted" : "rejected";
}

// 기대 글이 비어 있으면 "오류 없이 받음"이고, 아니면 이어 붙인 오류 목록과 정확히 같아야 한다.
inline void expect_errors(const std::string& label, const Outcome& outcome, const std::string& expected) {
    const std::string actual =
            verdict_text(outcome) == "accepted" && outcome.errors.empty() ? "" : joined(outcome.errors);
    const bool right_verdict = verdict_text(outcome) == (expected.empty() ? "accepted" : "rejected");
    if (!right_verdict || actual != expected) {
        fail_case(
                label,
                verdict_text(outcome) + ": " + joined(outcome.errors),
                expected.empty() ? "accepted" : expected
        );
    }
}

// 문서를 받고 경고 목록이 기대와 정확히 같다("" = 경고 없음).
inline void expect_warnings(const std::string& label, const Outcome& outcome, const std::string& expected) {
    expect_errors(label, outcome, "");
    expect_equal(label + " (warnings)", joined(outcome.warnings), expected);
}

// Examples 표의 한 행: 입력 바이트, 기대하는 정확한 오류 목록(""= 받음), 기대 kind.
struct ErrorCase {
    std::string input;
    std::string expected;
    std::int32_t kind = PURPLEX_RULES_KIND_ANY;
};

inline void check_validate_cases(const std::vector<ErrorCase>& cases) {
    for (const ErrorCase& row : cases) {
        expect_errors(row.input, run_validate(row.input, row.kind), row.expected);
    }
}

// 같은 행을 공유 컨텍스트로 normalize에 통과시킨다(1~4단계 오류는 validate와 같아야 한다).
inline void check_normalize_cases(const std::vector<ErrorCase>& cases) {
    const NormalizeContext context = standard_context();
    for (const ErrorCase& row : cases) {
        expect_errors(row.input, run_normalize(row.input, context, row.kind), row.expected);
    }
}

inline std::string fixture(const std::string& relative_path) {
    return contract_samples::read_text("rules/" + relative_path);
}

inline std::string hex16(std::uint64_t value) {
    static const char* const digits = "0123456789abcdef";
    std::string text(16, '0');
    for (int index = 15; index >= 0; --index) {
        text[static_cast<std::size_t>(index)] = digits[value & 0xF];
        value >>= 4;
    }
    return text;
}

// 제품 코드와 따로 쓴 기준 FNV-1a 64(오프셋 기저와 소수는 명세에서).
inline std::uint64_t reference_fnv1a(const std::string& bytes) {
    std::uint64_t hash = 0xcbf29ce484222325ULL;
    for (const char letter : bytes) {
        hash ^= static_cast<std::uint8_t>(letter);
        hash *= 0x100000001b3ULL;
    }
    return hash;
}

inline const char* kind_name(std::int32_t kind) {
    switch (kind) {
    case PURPLEX_RULES_KIND_LDAP_RULE_SET:
        return "LdapRuleSet";
    case PURPLEX_RULES_KIND_RPC_RULE_SET:
        return "RpcRuleSet";
    case PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET:
        return "RpcPlatformFilterSet";
    default:
        return "Any";
    }
}

} // namespace rules_test
