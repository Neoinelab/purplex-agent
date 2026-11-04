#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kBlockOnly = R"j({"action":"block","audit":true})j";
const std::string kBlockSearch = R"j({"action":"block","audit":true,"match":{"operations":["search"]}})j";
const std::string kStarMixed = "\"*\"는 다른 값과 함께 쓸 수 없습니다 (\"*\"만 쓰거나 키를 빼세요)";
const std::string kRpcStar = "RPC 조건에는 \"*\"를 쓸 수 없습니다 (조건이 없으면 키를 빼세요)";
const std::string kEmptyWithHint = "빈 문자열은 사용할 수 없습니다 (조건이 없으면 키를 빼세요)";

struct RuleCase {
    std::string document;
    std::string expected_rule;
};

} // namespace

// Scenario: RULE-001/S-10 "조건 없음" 표기는 정규화 문서에서 키째 빠진다.
PURPLEX_TEST(no_condition_notations_disappear_from_the_normalized_rule) {
    // Given LDAP 목록, LDAP 문자열, RPC 조건, except에 대한 "조건 없음"의 모든 표기.
    const std::vector<RuleCase> cases = {
            {ldap(R"j({"action":"block","match":{"operations":["search"],"users":null}})j"), kBlockSearch},
            {ldap(R"j({"action":"block","match":{"operations":["search"],"users":[]}})j"), kBlockSearch},
            {ldap(R"j({"action":"block","match":{"operations":["search"],"users":["*"]}})j"), kBlockSearch},
            {ldap(
                     R"j({"action":"block","match":{"operations":["search"],"dn":"*","filter":"*","scope":null}})j"
             ),
             kBlockSearch},
            {ldap(R"j({"action":"block","match":{}})j"), kBlockOnly},
            {ldap(R"j({"action":"block","match":null})j"), kBlockOnly},
            {ldap(R"j({"action":"block","match":{"users":["*"],"ips":["*"]}})j"), kBlockOnly},
            {ldap(R"j({"action":"block","except":{"users":["*"]}})j"), kBlockOnly},
            {ldap(R"j({"action":"block","except":{"users":[],"groups":null,"ips":["*"]}})j"), kBlockOnly},
            {ldap(R"j({"action":"block","except":{}})j"), kBlockOnly},
            {rpc(R"j({"action":"block","match":{"opnum":3,"ip":null}})j"),
             R"j({"action":"block","audit":true,"verbose":false,"match":{"opnum":3}})j"},
    };
    const NormalizeContext context = standard_context();
    for (const RuleCase& row : cases) {
        // When 정규화하면, Then rules[0]에는 빈 조건의 키가 없고 빈 match나 except도 없다.
        const Outcome outcome = run_normalize(row.document, context);
        expect_errors(row.document, outcome, "");
        expect_equal(row.document, rules_of(outcome.canonical), row.expected_rule);
    }
}

// Scenario: RULE-001/S-11 "*"를 실제 값과 섞거나 RPC 조건에 쓰면 거부된다.
PURPLEX_TEST(star_mixed_with_values_or_used_in_rpc_conditions_is_rejected) {
    // Given 실제 값 옆의 "*", 그리고 RPC 조건의 "*".
    // When 검증하면, Then 각각 조건 위치에서 명세된 메시지로 거부된다.
    check_validate_cases({
            {ldap(R"j({"action":"block","match":{"users":["CORP\\alice","*"]}})j"),
             "rules[0].match.users: " + kStarMixed},
            {ldap(R"j({"action":"block","match":{"users":["*","*"]}})j"),
             "rules[0].match.users: " + kStarMixed},
            {ldap(R"j({"action":"block","except":{"groups":["*","CORP\\Domain Admins"]}})j"),
             "rules[0].except.groups: " + kStarMixed},
            {rpc(R"j({"action":"block","match":{"uuid":"*"}})j"), "rules[0].match.uuid: " + kRpcStar},
            {rpc(R"j({"action":"block","match":{"protocol":"*"}})j"), "rules[0].match.protocol: " + kRpcStar},
            {rpc(R"j({"action":"block","match":{"ip":"*"}})j"), "rules[0].match.ip: " + kRpcStar},
    });
}

// Scenario: RULE-001/S-12 빈 문자열은 어디서든 거부된다.
PURPLEX_TEST(empty_strings_are_rejected_everywhere_except_descriptions) {
    // Given 목록 항목, 문자열 조건, name, version의 빈 문자열.
    // When 검증하면, Then 메시지가 키를 빼야 하는지 알려 준다.
    check_validate_cases({
            {ldap(R"j({"action":"block","match":{"users":[""]}})j"),
             "rules[0].match.users[0]: 빈 문자열은 사용할 수 없습니다"},
            {ldap(R"j({"action":"block","match":{"dn":""}})j"), "rules[0].match.dn: " + kEmptyWithHint},
            {ldap(R"j({"action":"block","match":{"oid":""}})j"), "rules[0].match.oid: " + kEmptyWithHint},
            {ldap(R"j({"action":"block","match":{"scope":""}})j"), "rules[0].match.scope: " + kEmptyWithHint},
            {ldap(R"j({"action":"block","match":{"filter":""}})j"),
             "rules[0].match.filter: " + kEmptyWithHint},
            {ldap(R"j({"action":"block","except":{"ips":[""]}})j"),
             "rules[0].except.ips[0]: 빈 문자열은 사용할 수 없습니다"},
            {rpc(R"j({"action":"block","match":{"protocol":""}})j"),
             "rules[0].match.protocol: " + kEmptyWithHint},
            {ldap(R"j({"name":"","action":"block"})j"), "rules[0].name: 빈 문자열은 사용할 수 없습니다"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":""},"rules":[]})j",
             "metadata.version: 빈 문자열은 사용할 수 없습니다"},
    });
    // And 빈 description은 그대로 유지된다.
    const Outcome kept = run_normalize(ldap(R"j({"description":"","action":"block"})j"), standard_context());
    expect_errors("empty description", kept, "");
    expect_equal(
            "empty description kept",
            rules_of(kept.canonical),
            R"j({"description":"","action":"block","audit":true})j"
    );
}
