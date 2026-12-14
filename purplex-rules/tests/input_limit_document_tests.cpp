// LDAP-008: 규칙 문서 settings.inputLimits 의 검증, 정규화, 예시 파일 확인.
#include <string>
#include <vector>

#include "core_bridge.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kHead =
        R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":null,"updatedAt":"2026-11-04T00:00:00Z"},)j";

const std::string kSixDefaults =
        R"j("maxFieldBytes":1048576,"maxFilterDepth":32,"maxFilterItems":65536,"maxFilterBytes":1048576,"maxAttributeCount":65536,"maxAttributeBytes":4194304)j";

// settings 값이 비어 있으면 settings 키를 쓰지 않은 문서다.
std::string ldap_settings(const std::string& settings) {
    const std::string member = settings.empty() ? "" : R"j("settings":)j" + settings + ",";
    return R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet",)j" + member + R"j("rules":[]})j";
}

std::string with_limits(const std::string& members) {
    return ldap_settings(R"j({"inputLimits":{)j" + members + "}}");
}

std::string limit_member(const std::string& key, const std::string& token) {
    return "\"" + key + "\":" + token;
}

struct SettingsCase {
    std::string input;
    std::string settings;
};

struct RangeCase {
    std::string key;
    std::string token;
    std::string range;
};

struct SampleCase {
    std::string input;
    std::string canonical;
    std::string hash;
};

} // namespace

// Scenario: LDAP-008/S-01 기본값과 다른 항목만 정해진 순서로 정규화 문서에 남는다.
PURPLEX_TEST(only_limits_that_differ_from_the_default_stay_in_the_canonical_bytes_in_fixed_order) {
    const std::string plain = R"j({"debug":false})j";
    // Given 입력 문서와 공유 문맥.
    const std::vector<SettingsCase> cases = {
            {ldap_settings(""), plain},
            {ldap_settings(R"j({"debug":false})j"), plain},
            {ldap_settings(R"j({"inputLimits":null})j"), plain},
            {with_limits(""), plain},
            {with_limits(kSixDefaults), plain},
            {with_limits(R"j("maxFilterDepth":16)j"),
             R"j({"debug":false,"inputLimits":{"maxFilterDepth":16}})j"},
            {with_limits(R"j("maxAttributeBytes":8388608,"maxFilterDepth":16,"maxFilterItems":65536)j"),
             R"j({"debug":false,"inputLimits":{"maxFilterDepth":16,"maxAttributeBytes":8388608}})j"},
            {ldap_settings(R"j({"inputLimits":{"maxFieldBytes":65536},"debug":true})j"),
             R"j({"debug":true,"inputLimits":{"maxFieldBytes":65536}})j"},
            {with_limits(
                     R"j("maxAttributeBytes":65536,"maxAttributeCount":1024,"maxFilterBytes":65536,"maxFilterItems":512,"maxFilterDepth":8,"maxFieldBytes":65536)j"
             ),
             R"j({"debug":false,"inputLimits":{"maxFieldBytes":65536,"maxFilterDepth":8,"maxFilterItems":512,"maxFilterBytes":65536,"maxAttributeCount":1024,"maxAttributeBytes":65536}})j"},
    };
    const NormalizeContext context = standard_context();
    for (const SettingsCase& row : cases) {
        // When 정규화한다.
        const Outcome outcome = run_normalize(row.input, context);
        // Then 통과하고 정규화 바이트는 앞부분 뒤에 settings 와 빈 rules 가 붙은 바이트다.
        expect_errors(row.input, outcome, "");
        expect_equal(
                row.input, outcome.canonical, kHead + R"j("settings":)j" + row.settings + R"j(,"rules":[]})j"
        );
    }
}

// Scenario: LDAP-008/S-02 여섯 키 모두 허용 범위의 양 끝 값을 받는다.
PURPLEX_TEST(every_limit_accepts_both_ends_of_its_allowed_range) {
    // Given 키마다 최소값과 최대값 하나씩.
    const std::vector<std::string> members = {
            limit_member("maxFieldBytes", "65536"),
            limit_member("maxFieldBytes", "4194304"),
            limit_member("maxFilterDepth", "8"),
            limit_member("maxFilterDepth", "32"),
            limit_member("maxFilterItems", "512"),
            limit_member("maxFilterItems", "262144"),
            limit_member("maxFilterBytes", "65536"),
            limit_member("maxFilterBytes", "4194304"),
            limit_member("maxAttributeCount", "1024"),
            limit_member("maxAttributeCount", "262144"),
            limit_member("maxAttributeBytes", "65536"),
            limit_member("maxAttributeBytes", "16777216"),
    };
    for (const std::string& member : members) {
        // When 검증한다. Then 통과이고 오류는 0개다.
        expect_errors(member, run_validate(with_limits(member)), "");
    }
}

// Scenario: LDAP-008/S-03 허용 범위를 한 칸이라도 벗어나면 범위 오류로 거부한다.
PURPLEX_TEST(a_limit_one_step_outside_its_range_is_rejected_with_the_range_and_the_token) {
    // Given 범위 밖 값.
    const std::vector<RangeCase> cases = {
            {"maxFieldBytes", "65535", "65536~4194304"},
            {"maxFieldBytes", "4194305", "65536~4194304"},
            {"maxFilterDepth", "7", "8~32"},
            {"maxFilterDepth", "33", "8~32"},
            {"maxFilterItems", "511", "512~262144"},
            {"maxFilterItems", "262145", "512~262144"},
            {"maxFilterBytes", "65535", "65536~4194304"},
            {"maxFilterBytes", "4194305", "65536~4194304"},
            {"maxAttributeCount", "1023", "1024~262144"},
            {"maxAttributeCount", "262145", "1024~262144"},
            {"maxAttributeBytes", "65535", "65536~16777216"},
            {"maxAttributeBytes", "16777217", "65536~16777216"},
            {"maxFilterDepth", "0", "8~32"},
            {"maxFilterDepth", "-0", "8~32"},
            {"maxFilterDepth", "-1", "8~32"},
            {"maxFilterItems", "99999999999999999999", "512~262144"},
    };
    for (const RangeCase& row : cases) {
        const std::string input = with_limits(limit_member(row.key, row.token));
        // When 검증한다. Then 거부이고 오류는 범위 오류 한 줄이다.
        expect_errors(
                input,
                run_validate(input),
                "settings.inputLimits." + row.key + ": " + row.range + " 범위를 벗어났습니다 (" + row.token +
                        ")"
        );
    }
}

// Scenario: LDAP-008/S-04 정수가 아니거나 타입이 다르면 기존 문구로 거부한다.
PURPLEX_TEST(a_limit_that_is_not_an_integer_is_rejected_with_the_existing_wording) {
    // Given 정수가 아닌 토큰과 다른 타입의 값.
    check_validate_cases({
            {with_limits(R"j("maxFilterBytes":1048576.0)j"),
             "settings.inputLimits.maxFilterBytes: 정수가 아닙니다 (1048576.0)"},
            {with_limits(R"j("maxFilterDepth":3.2e1)j"),
             "settings.inputLimits.maxFilterDepth: 정수가 아닙니다 (3.2e1)"},
            {with_limits(R"j("maxFilterItems":"512")j"),
             "settings.inputLimits.maxFilterItems: 타입이 맞지 않습니다 (기대 정수, 실제 문자열)"},
            {with_limits(R"j("maxFieldBytes":null)j"),
             "settings.inputLimits.maxFieldBytes: 타입이 맞지 않습니다 (기대 정수, 실제 null)"},
            {with_limits(R"j("maxAttributeCount":true)j"),
             "settings.inputLimits.maxAttributeCount: 타입이 맞지 않습니다 (기대 정수, 실제 불리언)"},
            {ldap_settings(R"j({"inputLimits":[]})j"),
             "settings.inputLimits: 타입이 맞지 않습니다 (기대 객체, 실제 배열)"},
            {ldap_settings(R"j({"inputLimits":32})j"),
             "settings.inputLimits: 타입이 맞지 않습니다 (기대 객체, 실제 숫자)"},
    });
}

// Scenario: LDAP-008/S-05 모르는 키와 같은 키 두 번은 거부한다.
PURPLEX_TEST(an_unknown_or_repeated_limit_key_is_rejected) {
    // Given 모르는 키, 대소문자만 다른 키, 두 번 쓴 키.
    check_validate_cases({
            {with_limits(R"j("maxSpeed":1)j"), "settings.inputLimits.maxSpeed: 알 수 없는 키입니다"},
            {with_limits(R"j("MaxFilterDepth":16)j"),
             "settings.inputLimits.MaxFilterDepth: 알 수 없는 키입니다"},
            {with_limits(R"j("maxFilterDepth":16,"maxFilterDepth":20)j"),
             "settings.inputLimits.maxFilterDepth: 같은 객체 안에 키가 두 번 있습니다"},
    });
}

// Scenario: LDAP-008/S-06 RPC 규칙과 내장 필터 문서에는 inputLimits를 쓸 수 없다.
PURPLEX_TEST(rpc_documents_reject_input_limits_with_one_error_and_do_not_look_inside) {
    // Given RPC 종류 문서의 범위 밖 inputLimits.
    for (const std::string kind : {"RpcRuleSet", "RpcPlatformFilterSet"}) {
        const std::string input = R"j({"apiVersion":"purplex/v1","kind":")j" + kind +
                                  R"j(","settings":{"inputLimits":{"maxFilterDepth":99}},"rules":[]})j";
        // When 검증한다. Then 거부이고 오류는 한 줄이다.
        expect_errors(
                input, run_validate(input), "settings.inputLimits: " + kind + "에서는 사용할 수 없는 키입니다"
        );
    }
}

// Scenario: LDAP-008/S-07 inputLimits가 든 정규화 문서는 다시 정규화해도 같고 DLL 재읽기가 받는다.
PURPLEX_TEST(a_canonical_document_with_input_limits_is_a_fixed_point_and_can_be_reread) {
    // Given 상한이 든 정규화 문서 예시.
    const std::string canonical = fixture("extra/ldap-input-limits.canonical.json");
    // When 빈 SID 표와 기본 시각 0으로 다시 정규화한다.
    const Outcome outcome = run_normalize(canonical, NormalizeContext{0, {}});
    // Then 통과하고 바이트와 해시가 예시와 같다.
    expect_errors("renormalize", outcome, "");
    expect_equal("bytes", outcome.canonical, canonical);
    expect_equal("hash", hex16(outcome.hash), fixture("extra/ldap-input-limits.hash"));
    // And 재읽기 결과는 적용 가능이다.
    const RereadOutcome reread = core_reread(canonical, PURPLEX_RULES_KIND_LDAP_RULE_SET);
    expect_that("reread is applicable", reread.applicable && reread.reasons.empty());
}

// Scenario: LDAP-008/S-09 통과하는 상한 예시의 정규화 바이트와 해시.
PURPLEX_TEST(input_limit_samples_normalize_to_the_recorded_bytes_and_hash) {
    // Given 통과하는 예시와 normalize-context.tsv.
    const std::vector<SampleCase> cases = {
            {"ldap-install-default.json", "ldap-empty.canonical.json", "ldap-empty.hash"},
            {"extra/ldap-input-limits.json",
             "extra/ldap-input-limits.canonical.json",
             "extra/ldap-input-limits.hash"},
            {"appendix-b/b1-1.json", "appendix-b/b1-1.canonical.json", "appendix-b/b1-1.hash"},
    };
    const NormalizeContext context = standard_context();
    for (const SampleCase& row : cases) {
        // When 기대 kind 1로 정규화한다.
        const Outcome outcome = run_normalize(fixture(row.input), context, PURPLEX_RULES_KIND_LDAP_RULE_SET);
        // Then 통과이고 바이트와 해시가 기록과 같다.
        expect_errors(row.input, outcome, "");
        expect_equal(row.input, outcome.canonical, fixture(row.canonical));
        expect_equal(row.input + " hash", hex16(outcome.hash), fixture(row.hash));
    }
}

// Scenario: LDAP-008/S-10 거부되는 상한 예시의 오류 목록.
PURPLEX_TEST(rejected_input_limit_samples_give_the_recorded_errors_and_no_bytes) {
    // Given 거부되는 예시.
    for (const std::string id : {"ldap-input-limits-rejected", "rpc-input-limits", "platform-input-limits"}) {
        const std::string input = fixture("extra/" + id + ".json");
        const std::string errors = joined(fixture_lines("rules/extra/" + id + ".errors.txt"));
        // When 기대 kind 0으로 검증하고 정규화도 해 본다.
        const Outcome validated = run_validate(input);
        const Outcome normalized = run_normalize(input, standard_context());
        // Then 거부이고 오류 목록이 순서와 글자까지 같다.
        expect_errors(id, validated, errors);
        expect_errors(id + " normalize", normalized, errors);
        // And 정규화 바이트와 해시는 없다.
        expect_that(id + " has no bytes", !normalized.has_canonical && normalized.hash == 0);
    }
}
