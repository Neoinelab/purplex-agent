#include <string>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kLdapDocument = R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":[]})j";
const std::string kRpcDocument = R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet","rules":[]})j";

} // namespace

// Scenario: RULE-001/S-04 최상위·apiVersion·kind·rules 검사와 기대 kind.
PURPLEX_TEST(document_head_errors_come_in_fixed_order_and_expected_kind_is_enforced) {
    // Given 머리(최상위, apiVersion, kind, rules)가 잘못되었거나 올바른 문서들.
    // When 기대 kind로 검증하면, Then 오류 목록이 명세에 정해진 그대로다.
    check_validate_cases({
            {"[]", "문서: 최상위는 JSON 객체여야 합니다 (배열)"},
            {"\"x\"", "문서: 최상위는 JSON 객체여야 합니다 (문자열)"},
            {"{}", "apiVersion: 필수 키가 없습니다 / kind: 필수 키가 없습니다 / rules: 필수 키가 없습니다"},
            {R"j({"apiVersion":"purplex/v2","kind":"LdapRuleSet","rules":[]})j",
             "apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2)"},
            {R"j({"apiVersion":"Purplex/V1","kind":"LdapRuleSet","rules":[]})j",
             "apiVersion: 알 수 없는 형식 버전입니다 (Purplex/V1)"},
            {R"j({"apiVersion":1,"kind":"LdapRuleSet","rules":[]})j",
             "apiVersion: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자)"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRules","rules":[]})j",
             "kind: 알 수 없는 문서 종류입니다 (LdapRules)"},
            {R"j({"apiVersion":"purplex/v1","kind":"ldapruleset","rules":[]})j",
             "kind: 알 수 없는 문서 종류입니다 (ldapruleset)"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","kind":"RpcRuleSet","rules":[]})j",
             "kind: 같은 객체 안에 키가 두 번 있습니다"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":{}})j",
             "rules: 타입이 맞지 않습니다 (기대 배열, 실제 객체)"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","rules":null})j",
             "rules: 타입이 맞지 않습니다 (기대 배열, 실제 null)"},
            {kRpcDocument,
             "kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)",
             PURPLEX_RULES_KIND_LDAP_RULE_SET},
            {kLdapDocument,
             "kind: RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (LdapRuleSet)",
             PURPLEX_RULES_KIND_RPC_RULE_SET},
            {kRpcDocument,
             "kind: Windows 내장 RPC 필터 파일에는 RpcPlatformFilterSet 문서가 필요합니다 (RpcRuleSet)",
             PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET},
            {ldap(""), ""},
            {rpc(""), ""},
            {platform_filter(""), "", PURPLEX_RULES_KIND_RPC_PLATFORM_FILTER_SET},
    });
}
