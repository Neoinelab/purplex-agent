#include <string>
#include <vector>

#include "core_bridge.h"
#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kBlockOnly = "except는 block 규칙에서만 사용할 수 있습니다";

} // namespace

// Scenario: RULE-001/S-49 except는 block 규칙에서만 쓴다.
PURPLEX_TEST(except_with_remaining_items_is_rejected_on_allow_rules_only) {
    // Given allow 규칙의 except(남은 항목 있음, 비어 있음, null, 별표 하나)와 block 계열 규칙의 except.
    // When 검증하면, Then 남은 항목이 있는 allow만 규칙 번호와 함께 거부되고 나머지는 통과한다.
    check_validate_cases({
            {ldap(R"j({"action":"allow","match":{"users":["CORP\\alice"]},"except":{"ips":["10.0.0.5"]}})j"),
             "rules[0].except: " + kBlockOnly},
            {ldap(R"j({"match":{"users":["CORP\\alice"]},"except":{"ips":["10.0.0.5"]}})j"),
             "rules[0].except: " + kBlockOnly},
            {ldap(
                     R"j({"action":"block"},{"action":"allow","match":{"groups":["S-1-5-32-544"]},"except":{"users":["CORP\\alice"]}})j"
             ),
             "rules[1].except: " + kBlockOnly},
            {ldap(
                     R"j({"action":"allow","match":{"users":["CORP\\alice"]},"except":{"groups":["S-1-5-32-544"]}})j"
             ),
             "rules[0].except: " + kBlockOnly},
            {ldap(
                     R"j({"action":"allow","match":{"users":["CORP\\alice"]},"except":{"users":["*"],"ips":["10.0.0.5"]}})j"
             ),
             "rules[0].except: " + kBlockOnly},
            {ldap(R"j({"action":"ALLOW","match":{"users":["CORP\\alice"]},"except":{"ips":["10.0.0.5"]}})j"),
             "rules[0].except: " + kBlockOnly},
            {ldap(R"j({"action":"allow","match":{"users":["CORP\\alice"]},"except":{}})j"), ""},
            {ldap(R"j({"action":"allow","match":{"users":["CORP\\alice"]},"except":null})j"), ""},
            {ldap(R"j({"action":"allow","match":{"users":["CORP\\alice"]},"except":{"users":["*"]}})j"), ""},
            {ldap(
                     R"j({"action":"allow","match":{"users":["CORP\\alice"]},"except":{"users":["*"],"groups":[],"ips":null}})j"
             ),
             ""},
            {ldap(
                     R"j({"action":"block","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}})j"
             ),
             ""},
            {ldap(
                     R"j({"action":"BLOCK","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}})j"
             ),
             ""},
            {ldap(
                     R"j({"action":"DENY","match":{"operations":["delete"]},"except":{"users":["CORP\\alice"]}})j"
             ),
             ""},
    });
}

// Scenario: RULE-001/S-50 재읽기는 allow 규칙에 except가 있는 문서를 적용하지 않는다.
PURPLEX_TEST(re_read_does_not_apply_a_canonical_allow_rule_that_has_except) {
    // Given 정규화 모양이지만 allow 규칙에 except가 남아 있는 문서.
    std::string text = fixture("ldap-empty.canonical.json");
    const std::string marker = R"j("rules":[])j";
    text.replace(
            text.find(marker),
            marker.size(),
            R"j("rules":[{"action":"allow","audit":true,"match":{"users":["CORP\\alice"]},"except":{"ips":["10.0.0.5"]}}])j"
    );
    // When 재읽기하면, Then 적용할 수 없고 검증과 같은 이유가 나온다.
    const RereadOutcome outcome = core_reread(text, 1);
    expect_that("not applicable", !outcome.applicable);
    expect_equal("reason", joined(outcome.reasons), "rules[0].except: " + kBlockOnly);
}
