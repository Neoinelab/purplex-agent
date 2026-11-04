#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kNewlineError = "rules[0].name: 이름에 줄바꿈을 쓸 수 없습니다";

struct MetadataCase {
    std::string written;
    std::string canonical_metadata;
    std::string error;
};

std::string updated_at_error(const std::string& value) {
    return "metadata.updatedAt: ISO 8601 시각 형식이 아닙니다 (" + value + ")";
}

} // namespace

// Scenario: RULE-001/S-15 규칙 이름은 한 줄이고, 겹치면 경고만 남는다.
PURPLEX_TEST(rule_names_cannot_contain_line_breaks) {
    // Given 이스케이프된 LF나 CR이 든 이름.
    // When 검증하면, Then 문서는 거부된다.
    check_validate_cases({
            {ldap(R"j({"name":"a\nb","action":"block"})j"), kNewlineError},
            {ldap(R"j({"name":"a\rb","action":"block"})j"), kNewlineError},
    });
}

// Scenario: RULE-001/S-15 규칙 이름은 한 줄이고, 겹치면 경고만 남는다.
PURPLEX_TEST(duplicate_rule_names_only_warn_and_point_at_the_first_use) {
    // Given 반복된 이름과 대소문자만 다른 이름.
    const std::string laps = R"j({"name":"LAPS 차단","action":"block"})j";
    const std::string named_x = R"j({"name":"x","action":"block"})j";
    const std::string named_y = R"j({"name":"y","action":"block"})j";
    const std::string named_n = R"j({"name":"n","action":"block"})j";
    // When 검증하면, Then 문서는 통과하고 뒤쪽 사본이 순서대로 나열된다.
    expect_warnings(
            "one repeat",
            run_validate(ldap(named_x + "," + laps + "," + named_y + "," + laps)),
            "rules[3].name: 'LAPS 차단' 이름이 rules[1]과 겹칩니다"
    );
    expect_warnings(
            "three uses",
            run_validate(ldap(named_n + "," + named_n + "," + named_n)),
            "rules[1].name: 'n' 이름이 rules[0]과 겹칩니다 / rules[2].name: 'n' 이름이 rules[0]과 겹칩니다"
    );
    expect_warnings(
            "case differs", run_validate(ldap(laps + "," + R"j({"name":"laps 차단","action":"block"})j")), ""
    );
}

// Scenario: RULE-001/S-16 metadata.updatedAt·version의 정규화.
PURPLEX_TEST(updated_at_is_converted_to_utc_seconds_and_version_defaults_to_null) {
    // Given 여러 표기의 metadata와 컨텍스트 기본 시각 2026-11-04T00:00:00Z.
    const std::string default_time = R"j("updatedAt":"2026-11-04T00:00:00Z")j";
    const std::vector<MetadataCase> cases = {
            {R"j("metadata":{"updatedAt":"2026-11-02T09:00:00Z"},)j",
             R"j("metadata":{"version":null,"updatedAt":"2026-11-02T09:00:00Z"})j",
             ""},
            {R"j("metadata":{"updatedAt":"2026-11-02T18:00:00+09:00"},)j",
             R"j("metadata":{"version":null,"updatedAt":"2026-11-02T09:00:00Z"})j",
             ""},
            {R"j("metadata":{"updatedAt":"2026-11-02T09:00:00.789Z"},)j",
             R"j("metadata":{"version":null,"updatedAt":"2026-11-02T09:00:00Z"})j",
             ""},
            {R"j("metadata":{"updatedAt":"2026-01-01T03:00:00+09:00"},)j",
             R"j("metadata":{"version":null,"updatedAt":"2025-12-31T18:00:00Z"})j",
             ""},
            {"", R"j("metadata":{"version":null,)j" + default_time + "}", ""},
            {R"j("metadata":{"version":"3"},)j", R"j("metadata":{"version":"3",)j" + default_time + "}", ""},
            {R"j("metadata":{"description":"x","version":"7"},)j",
             R"j("metadata":{"version":"7",)j" + default_time + R"j(,"description":"x"})j",
             ""},
    };
    const NormalizeContext context = standard_context();
    for (const MetadataCase& row : cases) {
        // When 정규화하면, Then metadata는 고정된 키 순서로 쓰인다.
        const std::string input =
                R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet",)j" + row.written + R"j("rules":[]})j";
        const Outcome outcome = run_normalize(input, context);
        expect_errors(input, outcome, "");
        expect_equal(
                input,
                outcome.canonical,
                R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet",)j" + row.canonical_metadata +
                        R"j(,"rules":[]})j"
        );
    }
}

// Scenario: RULE-001/S-16 metadata.updatedAt·version의 정규화.
PURPLEX_TEST(malformed_or_out_of_range_updated_at_is_rejected) {
    // Given RFC 3339 date-time이 아니거나, 존재하지 않거나, UTC로 1~9999년 밖인 시각.
    const std::vector<std::string> bad = {
            "2026-11-02 09:00:00",
            "2026-11-02T09:00:00",
            "2026-02-30T00:00:00Z",
            "2026-11-02T09:00:60Z",
            "2026-11-02t09:00:00z",
            "0001-01-01T00:00:00+09:00"
    };
    const NormalizeContext context = standard_context();
    for (const std::string& value : bad) {
        // When 정규화하면, Then 문서는 쓴 값을 짚어 거부된다.
        const std::string input =
                R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet","metadata":{"updatedAt":")j" + value +
                R"j("},"rules":[]})j";
        expect_errors(value, run_normalize(input, context), updated_at_error(value));
    }
}
