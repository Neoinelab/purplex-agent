#include <cstdint>
#include <string>

#include "hook_config_call.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

void check_parse_rejected(const std::string& sample) {
    // Given contracts/hook-config/<sample>.json과 <sample>.errors.txt.
    const std::string document = hook_fixture(sample + ".json");
    // When purplex_rules_hook_config_parse를 부른다.
    const HookParse result = parse_hook_config(document);
    // Then 상태는 실패이고 config는 NULL이며 오류 목록은 .errors.txt와 같다.
    expect_that("call status 0 with a result", result.status == 0 && result.has_result);
    expect_that("verdict is rejected", result.verdict == PURPLEX_RULES_VERDICT_REJECTED);
    expect_that("config is NULL", !result.has_config);
    expect_equal("errors", joined_lines(result.errors), hook_fixture(sample + ".errors.txt"));
}

} // namespace

// Scenario: LDAP-001/S-14 문서를 해석하면 값을 조회할 수 있다.
PURPLEX_TEST(a_parsed_document_gives_offsets_log_path_and_rule_set_length) {
    // Given contracts/hook-config/b1-1.hook-config.json.
    const std::string document = hook_fixture("b1-1.hook-config.json");
    // When purplex_rules_hook_config_parse를 부른다.
    const HookParse result = parse_hook_config(document);
    // Then 상태는 성공이고 offsets, log_path, rule_set_length가 예시와 같다.
    expect_that(
            "accepted with a config", result.status == 0 && result.verdict == PURPLEX_RULES_VERDICT_ACCEPTED
    );
    expect_that("config returned", result.has_config);
    expect_that("offsets match offsets.tsv", result.offsets == fixture_offset_values());
    expect_equal("log path", result.log_path, hook_fixture("log-path.txt"));
    expect_equal(
            "rule set length",
            std::to_string(result.rule_set.size()),
            std::to_string(fixture("appendix-b/b1-1.canonical.json").size())
    );
}

// Scenario: LDAP-001/S-15 형식이 틀린 문서는 해석하지 않는다.
PURPLEX_TEST(a_document_of_another_kind_is_not_parsed) {
    check_parse_rejected("reject-kind");
}

// Scenario: LDAP-001/S-15 형식이 틀린 문서는 해석하지 않는다.
PURPLEX_TEST(a_document_with_a_missing_offsets_key_is_not_parsed) {
    check_parse_rejected("reject-missing");
}

// Scenario: LDAP-001/S-15 형식이 틀린 문서는 해석하지 않는다.
PURPLEX_TEST(a_document_with_a_different_key_order_is_not_parsed) {
    check_parse_rejected("reject-order");
}

// Scenario: LDAP-001/S-15 형식이 틀린 문서는 해석하지 않는다.
PURPLEX_TEST(a_document_with_a_space_is_not_parsed) {
    check_parse_rejected("reject-space");
}

// Scenario: LDAP-001/S-15 형식이 틀린 문서는 해석하지 않는다.
PURPLEX_TEST(a_document_with_a_duplicate_key_is_not_parsed) {
    check_parse_rejected("reject-duplicate");
}

// Scenario: LDAP-001/S-15 형식이 틀린 문서는 해석하지 않는다.
PURPLEX_TEST(a_document_with_search_version_three_is_not_parsed) {
    check_parse_rejected("reject-version");
}

// Scenario: LDAP-001/S-18 함수가 늘어도 ABI 버전은 그대로이다.
PURPLEX_TEST(the_seven_new_functions_are_callable_and_the_abi_version_stays_one) {
    // Given 테스트 실행 파일에 링크한 purplex-rules ABI.
    const PurplexRulesHookOffsets offsets = offsets_from_array(fixture_offset_values());
    const std::string rule_set = fixture("ldap-empty.canonical.json");
    const std::string log_path = hook_fixture("log-path.txt");
    // When 새 함수 7개를 부르고 ABI 버전과 구조체 크기를 조회한다.
    const HookBuild built = build_hook_config(rule_set, log_path, offsets);
    const PurplexRulesInput input{
            reinterpret_cast<const std::uint8_t*>(built.document.data()),
            built.document.size(),
            PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG
    };
    OwnedResult result;
    PurplexRulesHookConfig* config = nullptr;
    const std::int32_t parse_status = purplex_rules_hook_config_parse(&input, result.out(), &config);
    const bool seven_calls_returned_values =
            config != nullptr && purplex_rules_hook_config_offsets(config) != nullptr &&
            purplex_rules_hook_config_log_path(config) != nullptr &&
            purplex_rules_hook_config_rule_set_bytes(config) != nullptr &&
            purplex_rules_hook_config_rule_set_length(config) == rule_set.size();
    purplex_rules_hook_config_free(config);
    // Then 새 함수 7개가 모두 호출되고 ABI 버전은 1이며 새 상수와 구조체 크기가 정해진 값이다.
    expect_that("build and parse succeeded", built.status == 0 && parse_status == 0);
    expect_that("lookups and free were called", seven_calls_returned_values);
    check_that(purplex_rules_abi_version() == 1u);
    check_that(PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG == 4);
    check_that(sizeof(PurplexRulesHookOffsets) == 64);
}
