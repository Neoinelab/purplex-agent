#include <string>

#include "contract_samples.h"
#include "native_test.h"
#include "rules_call.h"

namespace {

void check_fixture_is_accepted(const char* relative_path, const char* expected_kind_text) {
    // Given
    const std::string text = contract_samples::read_text(relative_path);
    // When
    const rules_test::Validation outcome = rules_test::validate_text(text);
    // Then
    check_that(text.find(expected_kind_text) != std::string::npos);
    check_that(outcome.status == PURPLEX_RULES_OK);
    check_that(outcome.verdict == PURPLEX_RULES_VERDICT_ACCEPTED);
    check_that(outcome.errors.empty());
}

} // namespace

// Scenario: AGT-001/S-02 빈 규칙 문서 fixture는 네이티브와 C#에서 똑같이 통과한다.
PURPLEX_TEST(ldap_empty_rule_fixture_is_accepted) {
    check_fixture_is_accepted("rules/ldap-empty.json", "\"kind\": \"LdapRuleSet\"");
}

// Scenario: AGT-001/S-02 빈 규칙 문서 fixture는 네이티브와 C#에서 똑같이 통과한다.
PURPLEX_TEST(rpc_empty_rule_fixture_is_accepted) {
    check_fixture_is_accepted("rules/rpc-empty.json", "\"kind\": \"RpcRuleSet\"");
}
