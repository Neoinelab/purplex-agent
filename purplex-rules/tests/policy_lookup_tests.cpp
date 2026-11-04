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
PURPLEX_TEST(lookup_functions_give_names_json_verbose_and_debug_and_are_safe_for_null_and_bad_index) {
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
    expect_equal(
            "rule_json(1)",
            text_or_null(purplex_rules_policy_rule_json(ldap_ptr, 1)),
            R"j({"action":"block","audit":true,"match":{"operations":["delete"]}})j"
    );
    expect_equal("rule_json(2)", text_or_null(purplex_rules_policy_rule_json(ldap_ptr, 2)), "NULL");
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
    expect_equal("rule_json(0)", text_or_null(purplex_rules_policy_rule_json(nullptr, 0)), "NULL");
    expect_equal("rule_verbose(0)", number(purplex_rules_policy_rule_verbose(nullptr, 0)), "0");
    purplex_rules_policy_free(nullptr);
}

// Scenario: RULE-002/S-06 맞은 규칙 JSON은 정규화 문서의 규칙 객체 그대로다.
PURPLEX_TEST(the_matched_rule_json_is_the_rule_object_of_the_normalized_document_byte_for_byte) {
    // Given P(b1-3), P(b1-1), b1-1.canonical.json의 바이트 C,
    const CompiledPolicy spn_policy = policy_of_fixture("b1-3");
    const CompiledPolicy laps_policy = policy_of_fixture("b1-1");
    if (!policy_is_usable("b1-3", spn_policy) || !policy_is_usable("b1-1", laps_policy)) {
        return;
    }
    // When rule_json을 읽으면, Then P(b1-3)은 그룹이 SID로 바뀐 한 줄짜리 규칙 객체를 돌려준다.
    expect_equal(
            "b1-3 rule_json(0)",
            text_or_null(purplex_rules_policy_rule_json(spn_policy.get(), 0)),
            R"j({"name":"SPN 열거 차단","description":"서비스 계정 목록을 훑는 검색을 막는다","action":"block","audit":true,"match":{"operations":["search"],"filter":"(servicePrincipalName=*)"},"except":{"groups":["S-1-5-21-1111111111-2222222222-3333333333-1106"]}})j"
    );
    // And P(b1-1)의 객체를 C의 머리와 꼬리 사이에 다시 넣으면 C가 나온다.
    const std::string document = fixture("appendix-b/b1-1.canonical.json");
    const std::string head = document.substr(0, document.find("\"rules\":[") + std::string("\"rules\":[").size());
    const std::string rebuilt = head + text_or_null(purplex_rules_policy_rule_json(laps_policy.get(), 0)) + "," +
                                text_or_null(purplex_rules_policy_rule_json(laps_policy.get(), 1)) + "]}";
    expect_equal("b1-1 rebuilt", rebuilt, document);
}
