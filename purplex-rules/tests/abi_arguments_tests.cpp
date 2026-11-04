#include <cstddef>
#include <cstdint>
#include <string>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

constexpr std::int64_t kEarliestDefault = -62135596800LL;
constexpr std::int64_t kLatestDefault = 253402300799LL;

// 호출은 인수 오류로 실패해야 하고 결과는 NULL로 남아야 합니다.
void expect_argument_error(const std::string& label, const PurplexRulesNormalizeInput* input) {
    PurplexRulesResult* result = untouched_marker();
    const std::int32_t status = purplex_rules_normalize(input, &result);
    expect_equal(label + " status", std::to_string(status), std::to_string(PURPLEX_RULES_INVALID_ARGUMENT));
    expect_that(label + " result is NULL", result == nullptr);
}

PurplexRulesNormalizeInput normalize_input(const std::string& document, std::int64_t default_time) {
    return PurplexRulesNormalizeInput{as_input(document, PURPLEX_RULES_KIND_ANY), default_time, nullptr, 0};
}

std::string updated_at_of(std::int64_t default_time) {
    NormalizeContext context;
    context.default_updated_at = default_time;
    return run_normalize(fixture("ldap-empty.json"), context).canonical;
}

} // namespace

// Scenario: RULE-001/S-31 purplex_rules_normalize의 호출 인수 오류.
PURPLEX_TEST(normalize_rejects_a_bad_call_with_status_minus_one_and_a_null_result) {
    // Given ldap-empty.json으로 만든 올바른 호출.
    const std::string document = fixture("ldap-empty.json");
    const PurplexRulesNormalizeInput good = normalize_input(document, kContextUpdatedAt);
    const PurplexRulesSidEntry fine{"CORP\\A", "S-1-5-21-1-2-3-4"};
    OwnedResult control;
    expect_equal("control call status", std::to_string(purplex_rules_normalize(&good, control.out())), "0");
    expect_that("control call returns a result", control.get() != nullptr);
    // When 한 번에 한 곳만 잘못되면, Then 상태는 -1이고 *result는 NULL이다.
    expect_argument_error("input is NULL", nullptr);
    expect_equal(
            "result is NULL status",
            std::to_string(purplex_rules_normalize(&good, nullptr)),
            std::to_string(PURPLEX_RULES_INVALID_ARGUMENT)
    );
    PurplexRulesNormalizeInput no_bytes = good;
    no_bytes.document.bytes = nullptr;
    no_bytes.document.length = 5;
    expect_argument_error("bytes NULL with length 5", &no_bytes);
    PurplexRulesNormalizeInput bad_kind = good;
    bad_kind.document.expected_kind = 4;
    expect_argument_error("expected kind 4", &bad_kind);
    PurplexRulesNormalizeInput no_table = good;
    no_table.sid_entry_count = 1;
    expect_argument_error("count 1 without entries", &no_table);
    const PurplexRulesSidEntry nameless{nullptr, "S-1-5-21-1-2-3-4"};
    const PurplexRulesSidEntry sidless{"CORP\\A", nullptr};
    const PurplexRulesSidEntry not_a_sid{"CORP\\A", "not-a-sid"};
    const PurplexRulesSidEntry same_name_twice[] = {fine, {"CORP\\A", "S-1-5-21-1-2-3-5"}};
    const struct {
        const char* label;
        const PurplexRulesSidEntry* entries;
        std::size_t count;
    } tables[] = {
            {"name is NULL", &nameless, 1},
            {"sid is NULL", &sidless, 1},
            {"sid is not a SID", &not_a_sid, 1},
            {"same name twice", same_name_twice, 2},
    };
    for (const auto& table : tables) {
        PurplexRulesNormalizeInput with_table = good;
        with_table.sid_entries = table.entries;
        with_table.sid_entry_count = table.count;
        expect_argument_error(table.label, &with_table);
    }
    const PurplexRulesNormalizeInput too_early = normalize_input(document, kEarliestDefault - 1);
    const PurplexRulesNormalizeInput too_late = normalize_input(document, kLatestDefault + 1);
    expect_argument_error("default time one second before year 1", &too_early);
    expect_argument_error("default time one second after year 9999", &too_late);
}

// Scenario: RULE-001/S-31 purplex_rules_normalize의 호출 인수 오류.
PURPLEX_TEST(normalize_accepts_the_first_and_last_representable_default_time) {
    // Given 계약이 허용하는 가장 이른 기본 시각과 가장 늦은 기본 시각.
    // When 빈 LDAP fixture를 정규화하면, Then updatedAt이 정확히 그 초를 보여 준다.
    const std::string earliest = updated_at_of(kEarliestDefault);
    const std::string latest = updated_at_of(kLatestDefault);
    expect_that("earliest", earliest.find(R"j("updatedAt":"0001-01-01T00:00:00Z")j") != std::string::npos);
    expect_that("latest", latest.find(R"j("updatedAt":"9999-12-31T23:59:59Z")j") != std::string::npos);
}

// Scenario: RULE-001/S-32 새 조회 함수는 NULL·범위 밖·검증 결과에 안전한 값을 돌려준다.
PURPLEX_TEST(new_accessors_return_safe_values_for_null_out_of_range_and_validation_results) {
    // Given NULL 결과, 경고와 조회 항목이 하나씩인 검증 결과, 빈 문서의 검증 결과.
    PurplexRulesResult* none = nullptr;
    const std::string deny_document = ldap(R"j({"action":"deny","match":{"groups":["CORP\\A"]}})j");
    const PurplexRulesInput deny_input = as_input(deny_document, PURPLEX_RULES_KIND_ANY);
    const std::string empty_document = fixture("ldap-empty.json");
    const PurplexRulesInput empty_input = as_input(empty_document, PURPLEX_RULES_KIND_ANY);
    OwnedResult with_warning;
    OwnedResult validated_empty;
    check_that(purplex_rules_validate(&deny_input, with_warning.out()) == PURPLEX_RULES_OK);
    check_that(purplex_rules_validate(&empty_input, validated_empty.out()) == PURPLEX_RULES_OK);
    // When 조회 함수를 부르면, Then NULL은 중립 값을 돌려준다.
    expect_equal("null warning count", std::to_string(purplex_rules_result_warning_count(none)), "0");
    expect_that("null warning", purplex_rules_result_warning(none, 0) == nullptr);
    expect_equal("null kind", std::to_string(purplex_rules_result_kind(none)), "0");
    expect_that("null version", purplex_rules_result_version(none) == nullptr);
    expect_equal("null rule count", std::to_string(purplex_rules_result_rule_count(none)), "0");
    expect_equal("null lookup count", std::to_string(purplex_rules_result_lookup_count(none)), "0");
    expect_that("null lookup name", purplex_rules_result_lookup_name(none, 0) == nullptr);
    expect_equal("null lookup kind", std::to_string(purplex_rules_result_lookup_kind(none, 0)), "0");
    expect_that("null bytes", purplex_rules_result_canonical_bytes(none) == nullptr);
    expect_equal("null length", std::to_string(purplex_rules_result_canonical_length(none)), "0");
    expect_that("null hash", purplex_rules_result_hash(none) == 0);
    // And 실제 결과는 개수와 같은 번호와 아주 먼 번호에 대해 NULL 또는 0을 돌려준다.
    const PurplexRulesResult* warned = with_warning.get();
    expect_equal("warning count", std::to_string(purplex_rules_result_warning_count(warned)), "1");
    expect_equal("lookup count", std::to_string(purplex_rules_result_lookup_count(warned)), "1");
    expect_that("warning at count", purplex_rules_result_warning(warned, 1) == nullptr);
    expect_that(
            "warning far away", purplex_rules_result_warning(warned, static_cast<std::size_t>(-1)) == nullptr
    );
    expect_that("lookup name at count", purplex_rules_result_lookup_name(warned, 1) == nullptr);
    expect_equal("lookup kind at count", std::to_string(purplex_rules_result_lookup_kind(warned, 1)), "0");
    // And 검증 결과에는 정규화 바이트도 해시도 없다.
    const PurplexRulesResult* validated = validated_empty.get();
    expect_that("validation bytes", purplex_rules_result_canonical_bytes(validated) == nullptr);
    expect_equal("validation length", std::to_string(purplex_rules_result_canonical_length(validated)), "0");
    expect_that("validation hash", purplex_rules_result_hash(validated) == 0);
}
