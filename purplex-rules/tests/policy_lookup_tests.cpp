#include <string>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kNamedDocument =
        R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":true},"rules":[{"name":"n0","action":"block"},{"action":"block","match":{"operations":["delete"]}}]})j";

std::string text_or_null(const char* text) {
    return text != nullptr ? text : "NULL";
}

std::string number(std::int64_t value) {
    return std::to_string(value);
}

} // namespace

// Scenario: RULE-002/S-05 정책 조회 함수.
PURPLEX_TEST(lookup_functions_give_names_verbose_and_debug_and_are_safe_for_null_and_bad_index) {
    // Given settings.debug가 true인 이름 있는 LDAP 정책과 RPC fixture b2-7,
    const CompiledPolicy ldap_policy = policy_of(kNamedDocument);
    const CompiledPolicy rpc_policy = policy_of_fixture("b2-7");
    if (!policy_is_usable("named ldap policy", ldap_policy) || !policy_is_usable("b2-7", rpc_policy)) {
        return;
    }
    const PurplexRulesPolicy* ldap_ptr = ldap_policy.get();
    const PurplexRulesPolicy* rpc_ptr = rpc_policy.get();
    // When 조회 함수를 각각 부르면, Then 문서화된 값을 돌려준다.
    expect_equal("rule_name(0)", text_or_null(purplex_rules_policy_rule_name(ldap_ptr, 0)), "n0");
    expect_equal("rule_name(1)", text_or_null(purplex_rules_policy_rule_name(ldap_ptr, 1)), "");
    expect_equal("rule_name(2)", text_or_null(purplex_rules_policy_rule_name(ldap_ptr, 2)), "NULL");
    expect_equal("ldap rule_verbose(0)", number(purplex_rules_policy_rule_verbose(ldap_ptr, 0)), "0");
    expect_equal("ldap debug", number(purplex_rules_policy_debug(ldap_ptr)), "1");
    expect_equal("rpc rule_verbose(0)", number(purplex_rules_policy_rule_verbose(rpc_ptr, 0)), "1");
    expect_equal("rpc rule_verbose(1)", number(purplex_rules_policy_rule_verbose(rpc_ptr, 1)), "0");
    expect_equal("rpc rule_verbose(2)", number(purplex_rules_policy_rule_verbose(rpc_ptr, 2)), "0");
    expect_equal("rpc debug", number(purplex_rules_policy_debug(rpc_ptr)), "0");
}

// Scenario: RULE-002/S-05 정책 조회 함수.
PURPLEX_TEST(lookup_functions_on_a_null_policy_give_zero_or_null_and_free_does_nothing) {
    // Given 정책 없음, When 모든 조회 함수를 부르면, Then 0 / NULL이고 NULL 해제는 무해하다.
    expect_equal("hash", number(static_cast<std::int64_t>(purplex_rules_policy_hash(nullptr))), "0");
    expect_equal("rule_count", number(static_cast<std::int64_t>(purplex_rules_policy_rule_count(nullptr))), "0");
    expect_equal("kind", number(purplex_rules_policy_kind(nullptr)), "0");
    expect_equal("debug", number(purplex_rules_policy_debug(nullptr)), "0");
    expect_equal("rule_name(0)", text_or_null(purplex_rules_policy_rule_name(nullptr, 0)), "NULL");
    expect_equal("rule_verbose(0)", number(purplex_rules_policy_rule_verbose(nullptr, 0)), "0");
    purplex_rules_policy_free(nullptr);
}
