#include <cstdint>
#include <string>

#include "hook_config_call.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

constexpr const char* kSizeLimitError = "후킹 설정 문서: 크기가 상한 1048576바이트를 넘었습니다 (";

std::string empty_rule_set() {
    return contract_samples::read_text("rules/ldap-empty.canonical.json");
}

std::string fixture_log_path() {
    return hook_fixture("log-path.txt");
}

// 올바른 입력으로 만든 결과가 기대한 오류 목록 하나로 거부됐는지 봅니다.
void expect_build_rejected(const HookBuild& result, const std::string& error) {
    expect_that("status is 0", result.status == 0 && result.has_result);
    expect_that("verdict is rejected", result.verdict == PURPLEX_RULES_VERDICT_REJECTED);
    expect_equal("errors", joined_lines(result.errors), error);
    expect_that("no document bytes", result.document.empty());
}

void check_build_matches_fixture(const std::string& rules, const std::string& document_name) {
    // Given 규칙 묶음 예시와 offsets.tsv, log-path.txt.
    const std::string rule_set = contract_samples::read_text("rules/" + rules + ".canonical.json");
    const PurplexRulesHookOffsets offsets = offsets_from_array(fixture_offset_values());
    // When purplex_rules_hook_config_build를 부른다.
    const HookBuild result = build_hook_config(rule_set, fixture_log_path(), offsets);
    // Then 결과 바이트, 해시, kind가 예시와 같다.
    expect_that(
            "status 0 and accepted", result.status == 0 && result.verdict == PURPLEX_RULES_VERDICT_ACCEPTED
    );
    expect_equal("document bytes", result.document, hook_fixture(document_name + ".hook-config.json"));
    expect_equal("document hash", hex16(result.hash), hook_fixture(document_name + ".hook-config.hash"));
    expect_that("kind is 4", result.kind == PURPLEX_RULES_KIND_LDAP_HOOK_CONFIG && result.kind == 4);
}

// 규칙 묶음 이름 길이만 바꿔 완성된 문서 크기를 정확히 맞춥니다.
std::string rule_set_with_name(std::size_t name_length) {
    const std::string empty = empty_rule_set();
    return empty.substr(0, empty.size() - 2) + "{\"name\":\"" + std::string(name_length, 'a') +
           "\",\"action\":\"block\",\"audit\":false}]}";
}

HookBuild build_document_of_size(std::size_t document_size) {
    const std::size_t fixed = hook_fixture("ldap-empty.hook-config.json").size() - empty_rule_set().size();
    const std::size_t name_length = document_size - fixed - rule_set_with_name(0).size();
    return build_hook_config(
            rule_set_with_name(name_length), fixture_log_path(), offsets_from_array(fixture_offset_values())
    );
}

} // namespace

// Scenario: LDAP-001/S-11 같은 입력이면 C#과 네이티브가 같은 문서를 얻는다.
PURPLEX_TEST(the_empty_rule_set_builds_the_sample_document) {
    check_build_matches_fixture("ldap-empty", "ldap-empty");
}

// Scenario: LDAP-001/S-11 같은 입력이면 C#과 네이티브가 같은 문서를 얻는다.
PURPLEX_TEST(appendix_b_rule_set_one_builds_the_sample_document) {
    check_build_matches_fixture("appendix-b/b1-1", "b1-1");
}

// Scenario: LDAP-008/S-11 상한이 든 정규화 문서로 만든 후킹 설정 문서가 양쪽에서 같다.
PURPLEX_TEST(hook_config_with_input_limits_matches_the_shared_sample) {
    check_build_matches_fixture("extra/ldap-input-limits", "ldap-input-limits");
}

// Scenario: LDAP-001/S-12 규칙 묶음 구간의 바이트와 해시가 그대로 유지된다.
PURPLEX_TEST(the_rule_set_span_keeps_its_bytes_and_all_three_hashes) {
    // Given contracts/rules/appendix-b/b1-1.canonical.json과 그 .hash.
    const std::string canonical = fixture("appendix-b/b1-1.canonical.json");
    const std::string expected_hash = fixture("appendix-b/b1-1.hash");
    const HookBuild built =
            build_hook_config(canonical, fixture_log_path(), offsets_from_array(fixture_offset_values()));
    // When 후킹 설정 문서를 만들어 해석하고 규칙 묶음 구간을 정책으로 컴파일한다.
    const HookParse parsed = parse_hook_config(built.document);
    const PurplexRulesInput policy_input{
            reinterpret_cast<const std::uint8_t*>(parsed.rule_set.data()),
            parsed.rule_set.size(),
            PURPLEX_RULES_KIND_LDAP_RULE_SET
    };
    OwnedResult compiled_result;
    PurplexRulesPolicy* policy = nullptr;
    purplex_rules_policy_compile(&policy_input, compiled_result.out(), &policy);
    const std::uint64_t policy_hash = policy != nullptr ? purplex_rules_policy_hash(policy) : 0;
    purplex_rules_policy_free(policy);
    // Then 구간의 바이트는 canonical 파일과 같고 구간의 해시와 정책의 해시는 .hash와 같다.
    expect_equal("rule set bytes", parsed.rule_set, canonical);
    expect_equal("span hash", hex16(reference_fnv1a(parsed.rule_set)), expected_hash);
    expect_equal("policy hash", hex16(policy_hash), expected_hash);
}

// Scenario: LDAP-001/S-13 잘못된 입력으로는 문서를 만들지 않는다.
PURPLEX_TEST(a_zero_function_position_is_refused) {
    PurplexRulesHookOffsets offsets = offsets_from_array(fixture_offset_values());
    offsets.add_request = 0;
    expect_build_rejected(
            build_hook_config(empty_rule_set(), fixture_log_path(), offsets),
            "offsets.addRequest: 함수 위치는 1~4294967295여야 합니다 (0)"
    );
}

// Scenario: LDAP-001/S-13 잘못된 입력으로는 문서를 만들지 않는다.
PURPLEX_TEST(a_search_version_of_three_is_refused) {
    PurplexRulesHookOffsets offsets = offsets_from_array(fixture_offset_values());
    offsets.search_request_version = 3;
    expect_build_rejected(
            build_hook_config(empty_rule_set(), fixture_log_path(), offsets),
            "offsets.searchRequestVersion: 1 또는 2여야 합니다 (3)"
    );
}

// Scenario: LDAP-001/S-13 잘못된 입력으로는 문서를 만들지 않는다.
PURPLEX_TEST(an_extended_version_of_three_is_refused) {
    PurplexRulesHookOffsets offsets = offsets_from_array(fixture_offset_values());
    offsets.extended_request_version = 3;
    expect_build_rejected(
            build_hook_config(empty_rule_set(), fixture_log_path(), offsets),
            "offsets.extendedRequestVersion: 4 또는 5여야 합니다 (3)"
    );
}

// Scenario: LDAP-001/S-13 잘못된 입력으로는 문서를 만들지 않는다.
PURPLEX_TEST(an_empty_log_path_is_refused) {
    expect_build_rejected(
            build_hook_config(empty_rule_set(), "", offsets_from_array(fixture_offset_values())),
            "logPath: 빈 문자열은 사용할 수 없습니다"
    );
}

// Scenario: LDAP-001/S-13 잘못된 입력으로는 문서를 만들지 않는다.
PURPLEX_TEST(a_log_path_with_an_invalid_utf8_byte_is_refused) {
    expect_build_rejected(
            build_hook_config(
                    empty_rule_set(),
                    bytes_of({0x43, 0x3A, 0x5C, 0xFF}),
                    offsets_from_array(fixture_offset_values())
            ),
            "logPath: 올바른 UTF-8이 아닙니다"
    );
}

// Scenario: LDAP-001/S-13 잘못된 입력으로는 문서를 만들지 않는다.
PURPLEX_TEST(a_rule_set_with_a_space_is_refused_as_not_canonical) {
    // Given 정규화 문서의 첫 글자 뒤에 공백이 든 규칙 묶음(첫 다른 바이트는 offset 1).
    const std::string spaced = "{ " + empty_rule_set().substr(1);
    // When purplex_rules_hook_config_build를 부른다.
    // Then 상태는 실패이고 오류 목록은 재읽기 문구 하나이다.
    expect_build_rejected(
            build_hook_config(spaced, fixture_log_path(), offsets_from_array(fixture_offset_values())),
            "문서: 정규화 문서가 아닙니다 (offset 1에서 다름)"
    );
}

// Scenario: LDAP-001/S-16 문서 크기 상한의 경계.
PURPLEX_TEST(a_document_of_exactly_1048576_bytes_is_built) {
    const HookBuild result = build_document_of_size(1048576);
    expect_that("accepted", result.status == 0 && result.verdict == PURPLEX_RULES_VERDICT_ACCEPTED);
    expect_equal("document size", std::to_string(result.document.size()), "1048576");
}

// Scenario: LDAP-001/S-16 문서 크기 상한의 경계.
PURPLEX_TEST(a_document_of_1048577_bytes_is_refused_with_its_size) {
    expect_build_rejected(build_document_of_size(1048577), std::string(kSizeLimitError) + "1048577바이트)");
}
