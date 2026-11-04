#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kMatch = R"j("match":{"operations":["delete"],"ips":["10.0.0.1"]})j";
const std::string kDenyWarning = "rules[0].action: deny를 block으로 바꿔 적용합니다";
const std::string kAuditHint = "true, false, \"on\", \"off\" 중 하나여야 합니다 ";

// action이나 audit이 비어 있으면 키를 아예 쓰지 않습니다.
std::string rule_with(const std::string& action, const std::string& audit) {
    std::string members;
    if (!action.empty()) {
        members += R"j("action":)j" + action + ",";
    }
    if (!audit.empty()) {
        members += R"j("audit":)j" + audit + ",";
    }
    return ldap("{" + members + kMatch + "}");
}

struct AcceptedAction {
    std::string action;
    std::string audit;
    std::string expected_head;
    std::string warning;
};

struct RejectedAction {
    std::string action;
    std::string audit;
    std::string error;
};

struct ScopeCase {
    std::string operations;
    std::string scope;
    std::string expected;
};

} // namespace

// Scenario: RULE-001/S-08 action·audit의 받는 값과 정규화 값.
PURPLEX_TEST(action_and_audit_accept_the_documented_values_and_write_lowercase_defaults) {
    // Given action과 audit에 받는 모든 표기를 쓴 LDAP 규칙.
    const std::vector<AcceptedAction> accepted = {
            {R"j("allow")j", "true", R"j("action":"allow","audit":true)j", ""},
            {R"j("ALLOW")j", "", R"j("action":"allow","audit":true)j", ""},
            {R"j("Block")j", "false", R"j("action":"block","audit":false)j", ""},
            {R"j("deny")j", R"j("on")j", R"j("action":"block","audit":true)j", kDenyWarning},
            {R"j("DENY")j", R"j("off")j", R"j("action":"block","audit":false)j", kDenyWarning},
            {"", "", R"j("action":"allow","audit":true)j", ""},
    };
    const NormalizeContext context = standard_context();
    for (const AcceptedAction& row : accepted) {
        // When 정규화하면, Then 규칙은 소문자로 명시한 action과 audit으로 쓰인다.
        const std::string input = rule_with(row.action, row.audit);
        const Outcome outcome = run_normalize(input, context);
        expect_errors(input, outcome, "");
        expect_equal(input, rules_of(outcome.canonical), "{" + row.expected_head + "," + kMatch + "}");
        expect_equal(input, joined(outcome.warnings), row.warning);
    }
    const Outcome rpc_default = run_normalize(rpc(R"j({"action":"block","match":{"opnum":3}})j"), context);
    expect_equal("rpc defaults", rules_of(rpc_default.canonical),
                 R"j({"action":"block","audit":true,"verbose":false,"match":{"opnum":3}})j");
}

// Scenario: RULE-001/S-08 action·audit의 받는 값과 정규화 값.
PURPLEX_TEST(unknown_action_and_audit_values_are_rejected_with_the_written_value) {
    // Given 받는 값 집합 밖의 값.
    const std::vector<RejectedAction> rejected = {
            {R"j("permit")j", "true", "rules[0].action: allow 또는 block이어야 합니다 (permit)"},
            {"null", "true", "rules[0].action: 타입이 맞지 않습니다 (기대 문자열, 실제 null)"},
            {R"j("block")j", R"j("true")j", "rules[0].audit: " + kAuditHint + "(true)"},
            {R"j("block")j", R"j("ON")j", "rules[0].audit: " + kAuditHint + "(ON)"},
            {R"j("block")j", R"j("log")j", "rules[0].audit: " + kAuditHint + "(log)"},
            {R"j("block")j", "1", "rules[0].audit: " + kAuditHint + "(1)"},
            {R"j("block")j", "null", "rules[0].audit: " + kAuditHint + "(null)"},
    };
    // When 검증하면, Then 문서는 그 오류 하나로 거부된다.
    const NormalizeContext context = standard_context();
    for (const RejectedAction& row : rejected) {
        const std::string input = rule_with(row.action, row.audit);
        expect_errors(input, run_normalize(input, context), row.error);
    }
}

// Scenario: RULE-001/S-09 LDAP operations·scope 값.
PURPLEX_TEST(operations_and_scope_are_case_insensitive_and_unknown_values_are_rejected) {
    // Given 여러 방식으로 쓴 operations와 scope.
    const std::string all_operations =
            R"j(["add","delete","modify","modifydn","search","compare","extended"])j";
    const std::vector<ScopeCase> cases = {
            {R"j(["search"])j", R"j("subtree")j", R"j("match":{"operations":["search"],"scope":"subtree"})j"},
            {R"j(["SEARCH","ModifyDN"])j", R"j("ONE")j",
             R"j("match":{"operations":["search","modifydn"],"scope":"one"})j"},
            {all_operations, R"j("base")j", "\"match\":{\"operations\":" + all_operations + ",\"scope\":\"base\"}"},
            {R"j(["search"])j", R"j("*")j", R"j("match":{"operations":["search"]})j"},
    };
    const NormalizeContext context = standard_context();
    for (const ScopeCase& row : cases) {
        // When 정규화하면, Then 값은 소문자가 되고 "*" scope는 빠진다.
        const std::string input = ldap(R"j({"action":"block","match":{"operations":)j" + row.operations +
                                       R"j(,"scope":)j" + row.scope + "}}");
        const Outcome outcome = run_normalize(input, context);
        expect_errors(input, outcome, "");
        expect_equal(input, rules_of(outcome.canonical), "{\"action\":\"block\",\"audit\":true," + row.expected + "}");
    }
    check_normalize_cases({
            {ldap(R"j({"action":"block","match":{"operations":["search","bind"],"scope":"subtree"}})j"),
             "rules[0].match.operations[1]: 알 수 없는 작업입니다 (bind)"},
            {ldap(R"j({"action":"block","match":{"operations":["bogus"],"scope":"subtree"}})j"),
             "rules[0].match.operations[0]: 알 수 없는 작업입니다 (bogus)"},
            {ldap(R"j({"action":"block","match":{"operations":["search"],"scope":"one level"}})j"),
             "rules[0].match.scope: base, one, subtree 중 하나여야 합니다 (one level)"},
            {ldap(R"j({"action":"block","match":{"operations":["search"],"scope":"Base Level"}})j"),
             "rules[0].match.scope: base, one, subtree 중 하나여야 합니다 (Base Level)"},
    });
}
