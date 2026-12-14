// RPC-006 문서 형식: RpcRuleSet 규칙의 target 검증과 정규화.
#include <string>
#include <vector>

#include "native_test.h"
#include "rule_text.h"

using namespace rules_test;

namespace {

const std::string kEfsMatch = R"j("match":{"uuid":"df1941c5-fe89-4e79-bf10-463657acf44d"})j";
const std::string kBadTarget = "rules[0].target: dll, platform, both 중 하나여야 합니다 ";
const std::string kProtocolChoices =
        "rules[0].match.protocol: ncacn_ip_tcp, ncacn_np, ncacn_http, ncalrpc, remote 중 하나여야 합니다 ";
const std::string kBothRemote =
        "rules[0].match.protocol: target이 both인 규칙에는 remote를 쓸 수 없습니다 (platform으로 쓰세요)";
const std::string kRemovedKindDocument =
        R"j({"apiVersion":"purplex/v1","kind":"RpcPlatformFilterSet","rules":[]})j";
const std::string kRemovedKindError = "kind: 알 수 없는 문서 종류입니다 (RpcPlatformFilterSet)";

struct TargetRow {
    std::string rule;
    std::string normalized;
};

// protocol 검증 표의 한 행. error가 비어 있으면 통과이고 protocol에 written이 적힌다.
struct ProtocolRow {
    std::string target;
    std::string value;
    std::string written;
    std::string error;
};

std::string protocol_rule(const ProtocolRow& row) {
    return R"j({"action":"block",)j" + row.target +
           R"j("match":{"uuid":"df1941c5-fe89-4e79-bf10-463657acf44d","protocol":")j" + row.value +
           R"j("}})j";
}

std::int32_t normalize_status_of_kind_three(const std::string& input, bool& cleared) {
    const PurplexRulesNormalizeInput call{as_input(input, 3), kContextUpdatedAt, nullptr, 0};
    PurplexRulesResult* result = untouched_marker();
    const std::int32_t status = purplex_rules_normalize(&call, &result);
    cleared = result == nullptr;
    if (result != nullptr && result != untouched_marker()) {
        purplex_rules_result_free(result);
    }
    return status;
}

} // namespace

// Scenario: RPC-006/S-01 target은 대소문자 없이 받고 dll이 아닐 때만 verbose 뒤에 적는다.
PURPLEX_TEST(target_is_case_insensitive_and_written_after_verbose_only_when_not_dll) {
    // Given target이 없거나, dll이거나, 대소문자를 섞어 적었거나, match 뒤에 적은 규칙.
    const std::string plain = R"j({"action":"block","audit":true,"verbose":false,)j" + kEfsMatch + "}";
    const std::vector<TargetRow> rows = {
            {R"j({"action":"block",)j" + kEfsMatch + "}", plain},
            {R"j({"action":"block","target":"dll",)j" + kEfsMatch + "}", plain},
            {R"j({"action":"block","target":"platform",)j" + kEfsMatch + "}",
             R"j({"action":"block","audit":true,"verbose":false,"target":"platform",)j" + kEfsMatch + "}"},
            {R"j({"action":"block","target":"BOTH",)j" + kEfsMatch + "}",
             R"j({"action":"block","audit":true,"verbose":false,"target":"both",)j" + kEfsMatch + "}"},
            {"{" + kEfsMatch + R"j(,"target":"Platform","verbose":true,"action":"block"})j",
             R"j({"action":"block","audit":true,"verbose":true,"target":"platform",)j" + kEfsMatch + "}"},
    };
    const NormalizeContext context = standard_context();
    for (const TargetRow& row : rows) {
        // When 정규화한다.
        const Outcome outcome = run_normalize(rpc(row.rule), context);
        // Then 정규화 문서의 rules[0]이 기대와 같다.
        expect_errors(row.rule, outcome, "");
        expect_equal(row.rule, rules_of(outcome.canonical), row.normalized);
    }
}

// Scenario: RPC-006/S-02 틀린 target과 LdapRuleSet의 target은 거부한다.
PURPLEX_TEST(wrong_target_values_and_target_in_ldap_rules_are_rejected) {
    // Given 틀린 글자, 빈 글자, 문자열이 아닌 값, LdapRuleSet의 target.
    // When 검증한다. Then 오류는 정확히 한 줄이다.
    check_validate_cases({
            {rpc(R"j({"action":"block","target":"web",)j" + kEfsMatch + "}"), kBadTarget + "(web)"},
            {rpc(R"j({"action":"block","target":"",)j" + kEfsMatch + "}"), kBadTarget + "()"},
            {rpc(R"j({"action":"block","target":1,)j" + kEfsMatch + "}"),
             "rules[0].target: 타입이 맞지 않습니다 (기대 문자열, 실제 숫자)"},
            {rpc(R"j({"action":"block","target":null,)j" + kEfsMatch + "}"),
             "rules[0].target: 타입이 맞지 않습니다 (기대 문자열, 실제 null)"},
            {ldap(R"j({"action":"block","target":"dll","match":{"operations":["search"]}})j"),
             "rules[0].target: LdapRuleSet에서는 사용할 수 없는 키입니다"},
    });
}

// Scenario: RPC-006/S-03 protocol 검증은 target을 따른다.
PURPLEX_TEST(protocol_validation_follows_the_target_of_the_rule) {
    // Given target과 protocol 값의 조합.
    const std::string dll = R"j("target":"dll",)j";
    const std::string platform = R"j("target":"platform",)j";
    const std::string both = R"j("target":"both",)j";
    const std::vector<ProtocolRow> rows = {
            {"", "ip_tcp", "ip_tcp", ""},
            {dll, "remote", "remote", ""},
            {platform, "REMOTE", "remote", ""},
            {platform, "ip_tcp", "", kProtocolChoices + "(ip_tcp)"},
            {both, "ncacn_np", "ncacn_np", ""},
            {both, "tcp", "", kProtocolChoices + "(tcp)"},
            {both, "remote", "", kBothRemote},
            {R"j("target":"web",)j", "tcp", "", kBadTarget + "(web)"},
    };
    const NormalizeContext context = standard_context();
    for (const ProtocolRow& row : rows) {
        const std::string input = rpc(protocol_rule(row));
        // When 정규화한다.
        const Outcome outcome = run_normalize(input, context);
        // Then 통과하면 protocol은 소문자이고, 거부하면 그 오류 한 줄이다.
        expect_errors(input, outcome, row.error);
        if (row.error.empty()) {
            expect_that(
                    input + " protocol",
                    outcome.canonical.find(R"j("protocol":")j" + row.written + "\"") != std::string::npos
            );
        }
    }
    // And target이 match 뒤에 있어도 결과가 같다(BR-4).
    check_normalize_cases({
            {rpc(R"j({"action":"block","match":{"protocol":"remote"},"target":"both"})j"), kBothRemote},
            {rpc(R"j({"action":"block","match":{"protocol":"tcp"},"target":"platform"})j"),
             kProtocolChoices + "(tcp)"},
    });
}

// Scenario: RPC-006/S-04 없어진 문서 종류와 기대 kind 3은 받지 않는다.
PURPLEX_TEST(the_removed_document_kind_and_expected_kind_three_are_not_accepted) {
    // Given 없어진 종류의 문서. When 검증과 정규화를 한다. Then 알 수 없는 종류로 거부한다.
    expect_errors("validate", run_validate(kRemovedKindDocument), kRemovedKindError);
    expect_errors(
            "normalize",
            run_normalize(kRemovedKindDocument, standard_context(), PURPLEX_RULES_KIND_RPC_RULE_SET),
            kRemovedKindError
    );
    // Given 올바른 RPC 문서와 기대 kind 3. When 검증한다. Then 인수 오류이고 결과가 없다.
    const std::string document = rpc("");
    const PurplexRulesInput input = as_input(document, 3);
    PurplexRulesResult* result = untouched_marker();
    const std::int32_t status = purplex_rules_validate(&input, &result);
    expect_equal("validate kind 3 status", std::to_string(status), "-1");
    expect_that("validate kind 3 clears the result", result == nullptr);
    if (result != nullptr && result != untouched_marker()) {
        purplex_rules_result_free(result);
    }
    // And 정규화도 같다.
    bool cleared = false;
    const std::int32_t normalized = normalize_status_of_kind_three(document, cleared);
    expect_equal("normalize kind 3 status", std::to_string(normalized), "-1");
    expect_that("normalize kind 3 clears the result", cleared);
}
