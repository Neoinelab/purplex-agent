#include <string>
#include <vector>

#include "eval_policy.h"
#include "native_test.h"

using namespace rules_test;

namespace {

const std::string kGhostDocument =
        R"j({"apiVersion":"purplex/v1","kind":"LdapRuleSet","settings":{"debug":true},"rules":[{"action":"block","match":{"groups":["CORP\\Ghost Group"]}}]})j";
const std::string kGhostWarning =
        R"j(rules[0].match.groups[0]: 그룹 이름을 SID로 바꾸지 못해 아무에게도 맞지 않습니다 (CORP\Ghost Group))j";

struct CompileRow {
    std::string label;
    std::string document;
    std::int32_t kind;
    std::size_t count;
    std::int32_t debug;
    std::string warnings;
};

void check_compiled_row(const CompileRow& row) {
    const Outcome normalized = run_normalize(row.document, standard_context());
    expect_errors(row.label + " (normalize)", normalized, "");
    const CompiledPolicy policy(normalized.canonical, row.kind);
    expect_errors(row.label + " (compile)", policy.outcome(), "");
    expect_that(row.label + ": a policy exists", policy.ok());
    expect_equal(
            row.label + " (policy hash)",
            hex16(purplex_rules_policy_hash(policy.get())),
            hex16(normalized.hash)
    );
    expect_equal(row.label + " (result hash)", hex16(policy.outcome().hash), hex16(normalized.hash));
    expect_equal(
            row.label + " (rules)",
            std::to_string(purplex_rules_policy_rule_count(policy.get())),
            std::to_string(row.count)
    );
    expect_equal(
            row.label + " (kind)",
            std::to_string(purplex_rules_policy_kind(policy.get())),
            std::to_string(row.kind)
    );
    expect_equal(
            row.label + " (debug)",
            std::to_string(purplex_rules_policy_debug(policy.get())),
            std::to_string(row.debug)
    );
    expect_equal(row.label + " (warnings)", joined(policy.outcome().warnings), row.warnings);
    const Outcome again = run_normalize(normalized.canonical, standard_context());
    expect_equal(
            row.label + " (same warnings as re-normalizing)",
            joined(policy.outcome().warnings),
            joined(again.warnings)
    );
    expect_that(
            row.label + ": no canonical bytes in a compile result",
            !policy.outcome().has_canonical && policy.canonical_length() == 0
    );
}

} // namespace

// Scenario: RULE-002/S-01 정규화 문서는 정책이 된다.
PURPLEX_TEST(a_normalized_document_compiles_into_a_policy_with_the_same_hash_count_kind_and_debug_flag) {
    // Given 공유 컨텍스트로 정규화한 문서 다섯 개, When 그 정규화 바이트를 컴파일하면,
    // Then 정책과 결과가 정규화 결과와 일치한다.
    const std::vector<CompileRow> rows = {
            {"ldap-empty", fixture("ldap-empty.json"), 1, 0, 0, ""},
            {"b1-1", fixture("appendix-b/b1-1.json"), 1, 2, 0, ""},
            {"ghost group with debug", kGhostDocument, 1, 1, 1, kGhostWarning},
            {"b2-1", fixture("appendix-b/b2-1.json"), 2, 2, 0, ""},
            {"rpc-empty", fixture("rpc-empty.json"), 2, 0, 0, ""},
    };
    for (const CompileRow& row : rows) {
        check_compiled_row(row);
    }
}

namespace {

struct RejectRow {
    std::string label;
    std::string input;
    std::int32_t kind;
    std::string error;
};

std::string with_rules(const std::string& rule_text) {
    std::string text = fixture("ldap-empty.canonical.json");
    const std::string empty_rules = "\"rules\":[]";
    text.replace(text.find(empty_rules), empty_rules.size(), "\"rules\":[" + rule_text + "]");
    return text;
}

// 없어진 문서 종류를 적은 정규화 모양의 문서(RPC-006 BR-9).
std::string removed_kind_document() {
    std::string text = fixture("rpc-empty.canonical.json");
    const std::string current = "RpcRuleSet";
    text.replace(text.find(current), current.size(), "RpcPlatformFilterSet");
    return text;
}

} // namespace

// Scenario: RULE-002/S-03 정규화 문서가 아니거나 kind가 다르면 정책을 만들지 않는다.
PURPLEX_TEST(input_that_is_not_a_normalized_document_or_has_another_kind_gives_no_policy) {
    // Given 재읽기가 거부하는 입력, When 컴파일하면, Then 결과는 오류가 정확히 하나인 거부다.
    const std::vector<RejectRow> rows = {
            {"original b1-1 text",
             fixture("appendix-b/b1-1.json"),
             1,
             "문서: 정규화 문서가 아닙니다 (offset 1에서 다름)"},
            {"rpc document for ldap",
             fixture("rpc-empty.canonical.json"),
             1,
             "kind: LDAP 규칙 배포에는 LdapRuleSet 문서가 필요합니다 (RpcRuleSet)"},
            {"ldap document for rpc",
             fixture("ldap-empty.canonical.json"),
             2,
             "kind: RPC 규칙 배포에는 RpcRuleSet 문서가 필요합니다 (LdapRuleSet)"},
            {"removed platform filter kind",
             removed_kind_document(),
             2,
             "kind: 알 수 없는 문서 종류입니다 (RpcPlatformFilterSet)"},
            {"allow without condition",
             with_rules(R"j({"action":"allow","audit":true})j"),
             1,
             "rules[0]: 조건 없는 allow 규칙은 모든 block을 무력화하므로 허용하지 않습니다"},
            {"invalid utf-8",
             bytes_of({0x5B, 0x22, 0xC3, 0x28, 0x22, 0x5D}),
             1,
             "offset 2: 잘못된 UTF-8 바이트입니다"},
    };
    for (const RejectRow& row : rows) {
        const CompiledPolicy policy(row.input, row.kind);
        expect_errors(row.label, policy.outcome(), row.error);
        expect_that(row.label + ": no policy", !policy.ok());
    }
}

namespace {

PurplexRulesPolicy* policy_marker() {
    static unsigned char marker = 0;
    return reinterpret_cast<PurplexRulesPolicy*>(&marker);
}

struct CompileCall {
    std::string label;
    const PurplexRulesInput* input;
    bool give_result;
    bool give_policy;
};

void check_compile_call(const CompileCall& call) {
    PurplexRulesResult* result = untouched_marker();
    PurplexRulesPolicy* policy = policy_marker();
    const std::int32_t status = purplex_rules_policy_compile(
            call.input, call.give_result ? &result : nullptr, call.give_policy ? &policy : nullptr
    );
    expect_equal(call.label + " (status)", std::to_string(status), "-1");
    expect_that(call.label + ": *result is NULL when given", !call.give_result || result == nullptr);
    expect_that(call.label + ": *policy is NULL when given", !call.give_policy || policy == nullptr);
}

} // namespace

// Scenario: RULE-002/S-04 컴파일 호출 인수 오류.
PURPLEX_TEST(compile_argument_errors_give_status_minus_one_and_null_outputs) {
    // Given ldap-empty.canonical.json에 대한 정상 호출, When 인수 하나를 바꾸면, Then 상태는 -1이다.
    const std::string canonical = fixture("ldap-empty.canonical.json");
    const PurplexRulesInput good = as_input(canonical, 1);
    const PurplexRulesInput kind_zero = as_input(canonical, 0);
    const PurplexRulesInput kind_three = as_input(canonical, 3);
    const PurplexRulesInput kind_four = as_input(canonical, 4);
    const PurplexRulesInput null_bytes{nullptr, 5, 1};
    const std::vector<CompileCall> calls = {
            {"input is NULL", nullptr, true, true},
            {"result is NULL", &good, false, true},
            {"policy is NULL", &good, true, false},
            {"expected_kind 0", &kind_zero, true, true},
            {"expected_kind 3", &kind_three, true, true},
            {"expected_kind 4", &kind_four, true, true},
            {"bytes NULL with length 5", &null_bytes, true, true},
    };
    for (const CompileCall& call : calls) {
        check_compile_call(call);
    }
    // 대조군: 바뀌지 않은 호출은 성공하므로 위의 행은 바뀐 인수 때문에만 실패합니다.
    PurplexRulesResult* result = nullptr;
    PurplexRulesPolicy* policy = nullptr;
    check_that(purplex_rules_policy_compile(&good, &result, &policy) == 0);
    check_that(policy != nullptr);
    purplex_rules_policy_free(policy);
    purplex_rules_result_free(result);
}
