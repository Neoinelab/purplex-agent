#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kNoConditionAllow = "조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다";
const std::string kLdapAllowTarget = "LDAP allow 규칙에는 users·groups·ips 중 하나 이상이 필요합니다";

} // namespace

// Scenario: RULE-001/S-17 조건 없는 allow와 대상 없는 LDAP allow.
PURPLEX_TEST(allow_without_conditions_or_without_ldap_target_rejects_the_whole_document) {
    // Given 조건이 없거나, "조건 없음" 표기만 있거나, users/groups/ips가 없는 allow 규칙.
    // When 검증하면, Then 규칙 번호가 지목되며 문서는 거부되고 block만 있는 규칙은 통과한다.
    check_validate_cases({
            {ldap(R"j({"name":"나머지 모두 허용","action":"allow"})j"), "rules[0]: " + kNoConditionAllow},
            {ldap(R"j({"name":"이름만"})j"), "rules[0]: " + kNoConditionAllow},
            {rpc(R"j({"action":"allow","match":{}})j"), "rules[0]: " + kNoConditionAllow},
            {rpc(R"j({"action":"allow","target":"platform"})j"), "rules[0]: " + kNoConditionAllow},
            {ldap(R"j({"action":"allow","match":{"users":["*"],"ips":null}})j"), "rules[0]: " + kNoConditionAllow},
            {ldap(R"j({"action":"allow","match":{"operations":["search"]},"except":{"users":["CORP\\alice"]}})j"),
             "rules[0]: " + kLdapAllowTarget},
            {ldap(R"j({"action":"allow","match":{"operations":["search"],"users":["*"]}})j"),
             "rules[0]: " + kLdapAllowTarget},
            {ldap(R"j({"action":"allow","match":{"groups":["CORP\\Ghost Group"]}})j"), ""},
            {rpc(R"j({"action":"allow","match":{"protocol":"ncalrpc"}})j"), ""},
            {ldap(R"j({"name":"기본 차단","action":"block"})j"), ""},
            {ldap(R"j({"action":"allow"},{"action":"block"},{"action":"allow","match":{"dn":"DC=corp,DC=local"}})j"),
             "rules[0]: " + kNoConditionAllow + " / rules[2]: " + kLdapAllowTarget},
    });
}

// Scenario: RULE-001/S-18 앞 단계가 실패하면 뒤 단계는 보지 않고, 같은 단계 안의 오류는 문서 순서다.
PURPLEX_TEST(an_earlier_stage_failure_hides_later_stages_and_errors_follow_document_order) {
    // Given 여러 단계에 문제가 있는 문서.
    const std::vector<ErrorCase> cases = {
            {R"j({"apiVersion":"purplex/v2","rules":[1],})j", "offset 38: 후행 쉼표는 사용할 수 없습니다"},
            {R"j({"apiVersion":"purplex/v2","kind":"LdapRuleSet","rules":[{"atributes":1}]})j",
             "apiVersion: 알 수 없는 형식 버전입니다 (purplex/v2)"},
            {ldap(R"j({"action":"allow"},{"action":"block","match":{"atributes":["x"]}})j"),
             "rules[1].match.atributes: 알 수 없는 키입니다"},
            {ldap(R"j({"match":{"users":[""],"ips":["10.0.0.01"]},"action":"blok"})j"),
             "rules[0].match.users[0]: 빈 문자열은 사용할 수 없습니다 / "
             "rules[0].match.ips[0]: IPv4 주소에 앞자리 0을 쓸 수 없습니다 (10.0.0.01) / "
             "rules[0].action: allow 또는 block이어야 합니다 (blok)"},
            {ldap(R"j({"action":"deny"},{"action":"allow"})j"), "rules[1]: " + kNoConditionAllow},
    };
    // When 검증하면, Then 처음 실패한 단계만 문서 순서로 보고하고 경고는 없다.
    for (const ErrorCase& row : cases) {
        const Outcome outcome = run_validate(row.input);
        expect_errors(row.input, outcome, row.expected);
        expect_equal(row.input + " (warnings)", joined(outcome.warnings), "");
    }
}

// Scenario: RULE-001/S-19 오류·경고 100개 상한, 값 표시 길이, 제어 문자 이스케이프.
PURPLEX_TEST(more_than_100_errors_are_cut_with_a_summary_line) {
    // Given 잘못된 주소 150개와 100개.
    const auto bad_ips = [](int count) {
        std::string items;
        for (int index = 0; index < count; ++index) {
            items += (index == 0 ? "" : ",") + std::string("\"x") + std::to_string(index) + "\"";
        }
        return ldap(R"j({"action":"block","match":{"ips":[)j" + items + "]}}");
    };
    // When 검증하면, Then 150개는 오류 100개와 요약이 나오고 100개는 정확히 100개가 나온다.
    const Outcome many = run_validate(bad_ips(150));
    expect_equal("150 -> count", std::to_string(many.errors.size()), "101");
    expect_equal("150 -> first", many.errors.empty() ? "" : many.errors.front(),
                 "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (x0)");
    expect_equal("150 -> 100th", many.errors.size() < 100 ? "" : many.errors[99],
                 "rules[0].match.ips[99]: IP 주소나 CIDR 형식이 아닙니다 (x99)");
    expect_equal("150 -> summary", many.errors.size() < 101 ? "" : many.errors[100],
                 "문서: 오류가 100개를 넘어 나머지를 생략했습니다 (모두 150개)");
    const Outcome exact = run_validate(bad_ips(100));
    expect_equal("100 -> count", std::to_string(exact.errors.size()), "100");
}

// Scenario: RULE-001/S-19 오류·경고 100개 상한, 값 표시 길이, 제어 문자 이스케이프.
PURPLEX_TEST(more_than_100_warnings_are_cut_with_a_summary_line) {
    // Given 이름이 같은 규칙 151개.
    const Outcome outcome = run_validate(ldap(repeat(R"j({"name":"n","action":"block"},)j", 150) +
                                              R"j({"name":"n","action":"block"})j"));
    // When 검증하면, Then 문서는 통과하고 경고 100개와 요약이 나온다.
    expect_errors("151 same names", outcome, "");
    expect_equal("warning count", std::to_string(outcome.warnings.size()), "101");
    expect_equal("first warning", outcome.warnings.empty() ? "" : outcome.warnings.front(),
                 "rules[1].name: 'n' 이름이 rules[0]과 겹칩니다");
    expect_equal("100th warning", outcome.warnings.size() < 100 ? "" : outcome.warnings[99],
                 "rules[100].name: 'n' 이름이 rules[0]과 겹칩니다");
    expect_equal("summary warning", outcome.warnings.size() < 101 ? "" : outcome.warnings[100],
                 "문서: 경고가 100개를 넘어 나머지를 생략했습니다 (모두 150개)");
}

// Scenario: RULE-001/S-19 오류·경고 100개 상한, 값 표시 길이, 제어 문자 이스케이프.
PURPLEX_TEST(shown_values_are_cut_at_64_characters_and_control_characters_are_escaped) {
    // Given 70자 주소와 이스케이프된 줄바꿈이 든 값.
    const std::string long_value(70, 'x');
    const std::string reason = "rules[0].match.ips[0]: IP 주소나 CIDR 형식이 아닙니다 (";
    // When 검증하면, Then 값은 말줄임표로 잘리고 줄바꿈은 \u000a로 보인다.
    const Outcome cut = run_validate(ldap(R"j({"action":"block","match":{"ips":[")j" + long_value + R"j("]}})j"));
    expect_errors("long value", cut, reason + std::string(64, 'x') + "…)");
    const Outcome escaped = run_validate(ldap(R"j({"action":"block","match":{"ips":["a\nb"]}})j"));
    expect_errors("line feed", escaped, reason + R"j(a\u000ab))j");
    expect_that("no line feed byte in the error", escaped.errors.size() == 1 && escaped.errors[0].find('\n') == std::string::npos);
}

// Scenario: RULE-001/S-20 경고 목록.
PURPLEX_TEST(warnings_are_listed_in_document_order_for_validate_and_normalize) {
    // Given 경고 종류마다 그것을 일으키는 문서.
    const std::string deny_filter = R"j({"action":"deny","match":{"filter":"(cn=a"}})j";
    const std::string twin_x = R"j({"name":"x","action":"block"})j";
    const std::string ghost = R"j("groups":["CORP\\Ghost Group"])j";
    const std::string ghost_text = "(CORP\\Ghost Group)";
    const std::string filter_warning = "rules[0].match.filter: 검색 조건식을 해석하지 못해 글자 포함 비교로 대신합니다";
    const std::string deny_warning = "rules[0].action: deny를 block으로 바꿔 적용합니다";
    const std::string ghost_warning = ": 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 ";
    const std::string twin_warning = "rules[2].name: 'x' 이름이 rules[1]과 겹칩니다";
    const NormalizeContext context = standard_context();
    // When 처리하면, Then 목록이 정확히 이것들이다.
    expect_warnings("filter", run_validate(ldap(R"j({"action":"block","match":{"filter":"(servicePrincipalName=*"}})j")),
                    filter_warning);
    expect_warnings("ghost validate", run_validate(ldap("{\"action\":\"block\",\"match\":{" + ghost + "}}")), "");
    expect_warnings("ghost normalize", run_normalize(ldap("{\"action\":\"block\",\"match\":{" + ghost + "}}"), context),
                    "rules[0].match.groups[0]" + ghost_warning + ghost_text);
    expect_warnings("ghost except", run_normalize(ldap("{\"action\":\"block\",\"except\":{" + ghost + "}}"), context),
                    "rules[0].except.groups[0]" + ghost_warning + ghost_text);
    expect_warnings("mixed validate", run_validate(ldap(deny_filter + "," + twin_x + "," + twin_x)),
                    deny_warning + " / " + filter_warning + " / " + twin_warning);
    const std::string deny_ghost = R"j({"action":"deny","match":{)j" + ghost + "}}";
    expect_warnings("mixed normalize", run_normalize(ldap(deny_ghost + "," + twin_x + "," + twin_x), context),
                    deny_warning + " / rules[0].match.groups[0]" + ghost_warning + ghost_text + " / " + twin_warning);
}
