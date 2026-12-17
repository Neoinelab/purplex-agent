// LDAP-007 계약: C# Purplex.Agent.Core.Tests와 같은 contracts/rules/extra/ldap-users-sid.* 예시를 읽는다.
#include <string>

#include "core_bridge.h"
#include "fixture_catalog.h"
#include "native_test.h"

using namespace rules_test;

// Scenario: LDAP-009/S-02 사용자 하나의 변환 실패는 문서 전체를 거부한다.
PURPLEX_TEST(one_unresolved_user_rejects_the_complete_document) {
    const std::string document = R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"action":"block","match":{"users":["CORP\\alice","CORP\\missing"]}}]})j";
    const Outcome result = run_normalize(document, standard_context(), PURPLEX_RULES_KIND_LDAP_RULE_SET);
    check_that(result.verdict != PURPLEX_RULES_VERDICT_ACCEPTED);
    check_that(result.canonical.empty());
    check_that(joined(result.errors).find("rules[0].match.users[1]") != std::string::npos);
    check_that(joined(result.errors).find("missing") != std::string::npos);
}

// Scenario: LDAP-009/S-02 사용자 하나의 변환 실패는 문서 전체를 거부한다.
PURPLEX_TEST(one_unresolved_exempt_user_rejects_every_rule_in_the_document) {
    const std::string document = R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[{"action":"block","match":{"users":["CORP\\alice"]}},{"action":"block","match":{"operations":["search"]},"except":{"users":["CORP\\missing"]}}]})j";
    const Outcome result = run_normalize(document, standard_context(), PURPLEX_RULES_KIND_LDAP_RULE_SET);
    check_that(result.verdict == PURPLEX_RULES_VERDICT_REJECTED);
    check_that(result.canonical.empty());
    check_that(result.hash == 0);
    check_that(joined(result.errors).find("rules[1].except.users[0]") != std::string::npos);
}

// Scenario: LDAP-009/S-01 사용자와 예외 사용자 정규화에는 SID만 남는다.
// Scenario: LDAP-007/S-03 except.users도 같게 정규화되고 DLL이 같은 문서를 읽는다.
PURPLEX_TEST(users_and_except_users_by_name_get_sid_items_and_the_canonical_bytes_pass_the_reread) {
    // Given users와 except.users가 이름으로 적힌 예시 규칙 문서와 공유 정규화 컨텍스트.
    const std::string document = fixture("extra/ldap-users-sid.json");
    // When 정규화하고 그 바이트를 다시 읽으면,
    const Outcome normalized = run_normalize(document, standard_context(), PURPLEX_RULES_KIND_LDAP_RULE_SET);
    const RereadOutcome reread = core_reread(normalized.canonical, PURPLEX_RULES_KIND_LDAP_RULE_SET);
    // Then 두 목록에 SID 항목이 이름 뒤에 있고 기록된 해시·조회 목록과 같으며 재읽기가 통과한다.
    expect_errors("users sid", normalized, "");
    expect_warnings("users sid", normalized, "");
    expect_equal("users sid bytes", normalized.canonical, fixture("extra/ldap-users-sid.canonical.json"));
    expect_equal("users sid hash", hex16(normalized.hash), fixture("extra/ldap-users-sid.hash"));
    expect_equal(
            "users sid lookups",
            joined(lookup_lines(normalized.lookups)),
            joined(fixture_lines("rules/extra/ldap-users-sid.lookups.txt"))
    );
    expect_that("users sid reread applicable", reread.applicable && reread.reasons.empty());
}
