#include <string>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kUnknownKey = "알 수 없는 키입니다";
const std::string kDuplicateKey = "같은 객체 안에 키가 두 번 있습니다";

} // namespace

// Scenario: RULE-001/S-05 모르는 키와 다른 종류의 키.
PURPLEX_TEST(unknown_keys_and_keys_of_other_kinds_are_reported_with_their_path) {
    // Given 오타와 다른 종류의 문서에만 있는 키.
    // When 검증하면, Then 키 이름이 지목되고 그 값은 더 보지 않는다.
    check_validate_cases({
            {ldap(R"j({"action":"block","match":{"operations":["search"],"atributes":["unicodePwd"]}})j"),
             "rules[0].match.atributes: " + kUnknownKey},
            {rpc(
                     R"j({"action":"block","match":{"uuid":"e3514235-4b06-11d1-ab04-00c04fc2dcd2"},"except":{"users":[""]}})j"
             ),
             "rules[0].except: RpcRuleSet에서는 사용할 수 없는 키입니다"},
            {ldap(R"j({"action":"block","verbose":true})j"),
             "rules[0].verbose: LdapRuleSet에서는 사용할 수 없는 키입니다"},
            {platform_filter(R"j({"action":"block","verbose":true})j"),
             "rules[0].verbose: RpcPlatformFilterSet에서는 사용할 수 없는 키입니다"},
            {R"j({"apiVersion":"purplex/v1","kind":"RpcRuleSet","settings":{"debug":true},"rules":[]})j",
             "settings.debug: RpcRuleSet에서는 사용할 수 없는 키입니다"},
            {rpc(R"j({"action":"block","match":{"users":["CORP\\alice"]}})j"),
             "rules[0].match.users: RpcRuleSet에서는 사용할 수 없는 키입니다"},
            {ldap(R"j({"action":"block","match":{"opnum":3}})j"),
             "rules[0].match.opnum: LdapRuleSet에서는 사용할 수 없는 키입니다"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metdata":{},"rules":[]})j",
             "metdata: " + kUnknownKey},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"owner":"x"},"rules":[]})j",
             "metadata.owner: " + kUnknownKey},
            {ldap(R"j({"action":"block","except":{"dn":"DC=corp,DC=local"}})j"),
             "rules[0].except.dn: " + kUnknownKey},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"Debug":false},"rules":[]})j",
             "settings.Debug: " + kUnknownKey},
            {ldap(R"j({"action":"block","bad\nkey":1})j"), R"j(rules[0].bad\u000akey: 알 수 없는 키입니다)j"},
    });
}

// Scenario: RULE-001/S-06 같은 객체 안의 중복 키.
PURPLEX_TEST(a_key_written_twice_in_one_object_is_reported_for_each_later_copy) {
    // Given 키가 반복되는 객체(대소문자가 다르거나 같은 경우).
    // When 검증하면, Then 뒤에 나오는 모든 키가 오류이고 그 값은 보지 않는다.
    check_validate_cases({
            {ldap(R"j({"action":"block","action":"allow"})j"), "rules[0].action: " + kDuplicateKey},
            {ldap(R"j({"action":"block","match":{"ips":["10.0.0.1"],"ips":["10.0.0.2"],"ips":["10.0.0.3"]}})j"),
             "rules[0].match.ips: " + kDuplicateKey + " / rules[0].match.ips: " + kDuplicateKey},
            {ldap(R"j({"action":"block","match":{"ips":["10.0.0.1"],"ips":["10.0.0.01"]}})j"),
             "rules[0].match.ips: " + kDuplicateKey},
            {ldap(R"j({"action":"block","Action":"allow"})j"), "rules[0].Action: " + kUnknownKey},
    });
}

// Scenario: RULE-001/S-07 타입이 다르면 기대·실제 타입을 알린다.
PURPLEX_TEST(type_mismatches_name_expected_and_actual_type_and_null_means_key_omitted) {
    // Given JSON 타입이 틀린 값과 선택 객체·조건의 null.
    // When 검증하면, Then 불일치마다 두 타입이 보고되고 null인 경우는 통과한다.
    check_validate_cases({
            {rpc(R"j({"action":"block","match":{"opnum":"3"}})j"),
             "rules[0].match.opnum: 타입이 맞지 않습니다 (기대 정수, 실제 문자열)"},
            {rpc(R"j({"action":"block","match":{"opnum":3.5}})j"),
             "rules[0].match.opnum: 정수가 아닙니다 (3.5)"},
            {rpc(R"j({"action":"block","match":{"opnum":1e2}})j"),
             "rules[0].match.opnum: 정수가 아닙니다 (1e2)"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":{"version":1.10},"rules":[]})j",
             "metadata.version: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자)"},
            {ldap(R"j({"action":"block","match":{"users":"CORP\\alice"}})j"),
             "rules[0].match.users: 타입이 맞지 않습니다 (기대 배열, 실제 문자열)"},
            {ldap(R"j({"action":"block","match":{"users":"*"}})j"),
             "rules[0].match.users: 타입이 맞지 않습니다 (기대 배열, 실제 문자열)"},
            {ldap(R"j({"action":"block","match":{"users":[1]}})j"),
             "rules[0].match.users[0]: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자)"},
            {ldap(R"j({"action":"block","match":{"dn":["DC=corp,DC=local"]}})j"),
             "rules[0].match.dn: 타입이 맞지 않습니다 (기대 문자열, 실제 배열)"},
            {ldap(R"j({"action":"block","match":[]})j"),
             "rules[0].match: 타입이 맞지 않습니다 (기대 객체, 실제 배열)"},
            {ldap(R"j("x")j"), "rules[0]: 타입이 맞지 않습니다 (기대 객체, 실제 문자열)"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":"off"},"rules":[]})j",
             "settings.debug: 타입이 맞지 않습니다 (기대 불리언, 실제 문자열)"},
            {rpc(R"j({"action":"block","verbose":"true"})j"),
             "rules[0].verbose: 타입이 맞지 않습니다 (기대 불리언, 실제 문자열)"},
            {ldap(R"j({"name":5,"action":"block"})j"),
             "rules[0].name: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자)"},
            {ldap(R"j({"name":null,"action":"block"})j"),
             "rules[0].name: 타입이 맞지 않습니다 (기대 문자열, 실제 null)"},
            {R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","metadata":null,"settings":null,"rules":[{"action":"block","match":null,"except":null}]})j",
             ""},
    });
}
